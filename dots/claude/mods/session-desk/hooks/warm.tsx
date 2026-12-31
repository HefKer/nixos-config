import { atom, read, update } from 'claude-code'
import type { EngineInterface, On } from 'claude-code'

import type { SharedKeep, WarmSession, WarmView } from '../types'

const PANE = 'session-warm'
const MINUTE = 60_000
const HOUR = 60 * MINUTE
const DAY = 24 * HOUR
const SOON = 15 * MINUTE
const EMPTY: WarmView = { list: [], isLoading: false, error: null, isColdShown: false }

const warm = atom({ plugin: 'session-desk', key: 'warm' } as const, EMPTY)

export const showSpan = (ms: number): string => {
  const minutes = Math.max(0, Math.round(ms / MINUTE))

  return minutes < 60 ? `${minutes}m` : `${Math.floor(minutes / 60)}h${minutes % 60 === 0 ? '' : ` ${minutes % 60}m`}`
}

// One line of JSON per session the app knows, then one per conversation used today: its last request that touched the cache.
const SCAN = `
find ~/.config/Claude/claude-code-sessions -name 'local_*.json' -exec jq -c '{app: .sessionId, id: .cliSessionId, title, isArchived}' {} + 2>/dev/null
find "\${CLAUDE_CONFIG_DIR:-$HOME/.claude}/projects" -maxdepth 2 -name '*.jsonl' -mmin -1440 | while IFS= read -r file; do
  tail -c 1000000 "$file" | grep -E '"cache_creation"|"type":"(custom|ai)-title"' | tail -n 80 | jq -Rnc --arg id "$(basename "$file" .jsonl)" '
    [inputs | fromjson? | select(.isSidechain != true)] as $all
    | ([$all[] | .customTitle // .aiTitle // empty] | last) as $title
    | [$all[] | select(.message.usage | . != null and (.cache_read_input_tokens // 0) + (.cache_creation_input_tokens // 0) > 0)]
    | ([.[].message.usage.cache_creation | select(.ephemeral_5m_input_tokens + .ephemeral_1h_input_tokens > 0)] | last) as $wrote
    | last | select(. != null)
    | {id: $id, title: $title, from: .entrypoint, cwd, at: .timestamp, isShort: (($wrote.ephemeral_1h_input_tokens // 1) == 0),
       tokens: (.message.usage | .input_tokens + .cache_read_input_tokens + .cache_creation_input_tokens)}'
done
exit 0`

type AppLine = { app: string; id: string; title: string | null; isArchived: boolean | null }
type TurnLine = { id: string; title: string | null; from: string; cwd: string; at: string; isShort: boolean; tokens: number }

/** The day's sessions, first to go cold first. Ones archived, or cleared since, are left out. */
export const joinSessions = (output: string, keeps: Readonly<Record<string, SharedKeep>>, now: number): WarmSession[] => {
  const lines = output.split('\n').filter(line => line !== '').map(line => JSON.parse(line) as AppLine | TurnLine)
  const apps = new Map(lines.flatMap(line => ('app' in line ? [[line.id, line] as const] : [])))

  return lines
    .flatMap((line): WarmSession[] => {
      if ('app' in line) {
        return []
      }
      const app = apps.get(line.id)
      const at = Date.parse(line.at)

      if (now - at > DAY || (app === undefined ? line.from !== 'cli' : app.isArchived === true)) {
        return []
      }
      const keep = keeps[line.id]
      const ends = Math.max(at + (line.isShort ? 5 * MINUTE : HOUR), keep === undefined || keep.pingedAt === 0 ? 0 : keep.pingedAt + HOUR)

      return [{ id: line.id, app: app?.app ?? null, title: app?.title ?? line.title ?? line.cwd.split('/').at(-1) ?? line.id, ends, until: keep?.until ?? null, tokens: line.tokens }]
    })
    .sort((a, b) => a.ends - b.ends)
}

/** Tells the other sessions how long this one is kept, which its conversation doesn't record. */
export async function shareKeep($: EngineInterface, keep: SharedKeep): Promise<void> {
  try {
    await $.store.set(`keep:${await $.session.id()}`, keep)
  } catch (error) {
    $.ui.log(`keep not shared: ${String(error)}`)
  }
}

async function readKeeps($: EngineInterface, now: number): Promise<Record<string, SharedKeep>> {
  const keeps: Record<string, SharedKeep> = {}

  for (const key of await $.store.keys()) {
    if (!key.startsWith('keep:')) {
      continue
    }
    const keep = (await $.store.get(key)) as SharedKeep | undefined

    if (keep === undefined || Math.max(keep.until ?? 0, keep.pingedAt + HOUR) < now) {
      await $.store.delete(key)
    } else {
      keeps[key.slice('keep:'.length)] = keep
    }
  }

  return keeps
}

async function load($: EngineInterface): Promise<void> {
  await update($, warm, v => ({ ...v, isLoading: true }))

  try {
    const now = await $.clock.now()
    const keeps = await readKeeps($, now)
    const { exitCode, stdout, stderr } = await $.process.run(['bash', '-c', SCAN])

    if (exitCode !== 0) {
      throw new Error(stderr.trim().split('\n').at(-1))
    }
    await update($, warm, v => ({ ...v, list: joinSessions(stdout, keeps, now), isLoading: false, error: null }))
  } catch (error) {
    await update($, warm, v => ({ ...v, isLoading: false, error: error instanceof Error ? error.message : String(error) }))
  }
}

/** When this session's cache ends by its saved conversation, for a restarted one: the engine knows nothing before the first reply. */
export async function readOwnEnd($: EngineInterface): Promise<number | null> {
  try {
    const { stdout } = await $.process.run(['bash', '-c', SCAN])
    const self = await $.session.id()

    return joinSessions(stdout, {}, await $.clock.now()).find(one => one.id === self)?.ends ?? null
  } catch (error) {
    $.ui.log(`cache end not read: ${String(error)}`)

    return null
  }
}

export async function openWarm($: EngineInterface): Promise<void> {
  await $.ui.open({ id: PANE, title: 'Warm sessions' })
  $.clock.after(0, () => load($))
}

/** Once a minute, while somebody can see it. */
export async function refreshWarm($: EngineInterface): Promise<void> {
  if ((await $.ui.panes()).some(pane => pane.id === PANE && pane.isShown)) {
    await load($)
  }
}

export function registerWarm(on: On): void {
  on('command.run', { command: 'warm' }, async $ => {
    await openWarm($)

    return { text: 'Warm sessions panel opened.' }
  })

  on('ui.render', { component: 'Pane', requestId: PANE }, async ($, e) => {
    const { Box, Button, Text } = $.ui.resolve(e)
    const { list, isLoading, error, isColdShown } = await read($, warm)
    const now = await $.clock.now()
    const self = await $.session.id()
    const groups = [
      { title: 'Going cold soon', of: list.filter(one => one.ends > now && one.ends - now <= SOON && !(one.until !== null && one.until > now)) },
      { title: 'Warm', of: list.filter(one => one.ends > now && (one.ends - now > SOON || (one.until !== null && one.until > now))) },
    ].filter(group => group.of.length > 0)
    const cold = list.filter(one => one.ends <= now).reverse()
    const row = (one: WarmSession) => {
      const left = one.ends <= now ? `cold for ${showSpan(now - one.ends)}` : one.until !== null && one.until > now ? `kept, ${showSpan(one.until - now)} left` : `${showSpan(one.ends - now)} left`
      const about = [left, `${Math.round(one.tokens / 1000)}k tokens`, ...(one.id === self ? ['this session'] : one.app === null ? ['terminal'] : [])]

      return (
        <Box justifyContent="space-between" alignItems="center" gap="sm">
          <Box flexDirection="column" flexShrink={1}>
            <Text>{one.title}</Text>
            <Text dimColor>{about.join(' · ')}</Text>
          </Box>
          {e.surface === 'desktop' && one.app !== null && one.id !== self && (
            <Button
              key={`open-${one.id}`}
              label="Open"
              onPress={async () => {
                // The app's own link to a session: its tool for this only opens a split view, and asks first.
                const { exitCode } = await $.process.run(['xdg-open', `claude://claude.ai/epitaxy/${one.app}`])

                if (exitCode !== 0) {
                  $.ui.toast('That session could not be opened')
                }
              }}
            />
          )}
        </Box>
      )
    }

    return (
      <Box flexDirection="column" gap="lg">
        {error !== null && <Text color="error">{error}</Text>}
        {groups.length === 0 && <Text dimColor>{isLoading && list.length === 0 ? 'Loading…' : 'No warm sessions'}</Text>}
        {groups.map(group => (
          <Box flexDirection="column" gap="sm">
            <Text bold>{group.title}</Text>
            {group.of.map(row)}
          </Box>
        ))}
        {cold.length > 0 && (
          <Box flexDirection="column" gap="sm">
            <Box>
              <Button key="cold" label={`${isColdShown ? 'Hide' : 'Show'} ${cold.length} cold`} dimColor onPress={() => update($, warm, v => ({ ...v, isColdShown: !v.isColdShown }))} />
            </Box>
            {isColdShown && cold.map(row)}
          </Box>
        )}
      </Box>
    )
  })
}
