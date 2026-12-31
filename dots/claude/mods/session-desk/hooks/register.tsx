import { atom, read, update } from 'claude-code'
import type { EngineInterface, Register } from 'claude-code'

import type { Desk, Keep, Step } from '../types'
import { archiveSession, fileSession, isBuilt, isPinned, readBuild } from './desk'
import { openIssues, registerIssues } from './issues'
import { openWarm, readOwnEnd, refreshWarm, registerWarm, shareKeep, showSpan } from './warm'
import { applyFound, findSteps, isRebuild, sectionFor } from './steps'

const PANE = 'session-desk'
const MINUTE = 60_000
const HOUR = 60 * MINUTE
const LONGEST = 8 * HOUR
const SPANS = [1, 2, 4, 8].map(hours => hours * HOUR)
// How long before the cache expires a request renews it: room for a few failed tries.
const MARGIN = 5 * MINUTE

const steps = atom({ plugin: 'session-desk', key: 'steps' } as const, [] as Step[], { shape: 'steps-1' })
const desk = atom({ plugin: 'session-desk', key: 'desk' } as const, { status: 'active', note: '', filed: null, declined: null, isLeaving: false } as Desk, { shape: 'desk-1' })
const keep = atom({ plugin: 'session-desk', key: 'keep' } as const, { until: null, pingedAt: 0 } as Keep, { shape: 'keep-1' })
// Moves once a minute, so what shows a time left is drawn again.
const now = atom({ plugin: 'session-desk', key: 'now' } as const, 0)
// When the cache ends by the saved conversation, until a reply tells.
const savedEnd = atom({ plugin: 'session-desk', key: 'savedEnd' } as const, null as number | null)
const isPicking = atom({ plugin: 'session-desk', key: 'isPicking' } as const, false)
const isDoneShown = atom({ plugin: 'session-desk', key: 'isDoneShown' } as const, false)

/** `2h`, `90m`, `1h30m` or `1.5h` in milliseconds; null for anything else. */
export const parseSpan = (text: string): number | null => {
  const [, hours, minutes] = /^(?:(\d+(?:\.\d+)?)\s*h)?\s*(?:(\d+)\s*m)?$/.exec(text.trim().toLowerCase()) ?? []
  const span = Number(hours ?? 0) * HOUR + Number(minutes ?? 0) * MINUTE

  return span > 0 ? span : null
}

const expiry = async ($: EngineInterface) => {
  const cache = (await $.session.usage()).promptCache
  const { pingedAt } = await read($, keep)

  const ends = cache?.expiresAt ?? (await read($, savedEnd))

  return ends === null ? null : Math.max(ends, pingedAt === 0 ? 0 : pingedAt + HOUR)
}

// The app pauses a session left for 30 minutes, unless a background task runs in it: a sleep is the lightest one.
const release = async ($: EngineInterface) => {
  const { hold } = await read($, keep)

  if (hold === undefined) {
    return
  }
  await update($, keep, ({ hold: _, ...k }) => k, { lasts: 'transcript' })
  await $.tool.call({ tool: 'TaskStop', task_id: hold }).catch(error => $.ui.log(`hold already gone: ${String(error)}`))
}

const holdOpen = async ($: EngineInterface, span: number): Promise<boolean> => {
  await release($)

  try {
    // Outlasts the keep, which stops it: one that ends by itself would wake Claude with a notice.
    const seconds = Math.ceil((span + HOUR) / 1000)
    const started = await $.tool.call({ tool: 'Bash', command: `sleep ${seconds}`, description: 'Keeps this session open for /keep', run_in_background: true })
    const hold = /"backgroundTaskId":"([^"]+)"/.exec(JSON.stringify(started))?.[1]

    if (hold === undefined) {
      return false
    }
    await update($, keep, k => ({ ...k, hold }), { lasts: 'transcript' })

    return true
  } catch (error) {
    $.ui.log(`no hold: ${String(error)}`)

    return false
  }
}

const pickStyle = async ($: EngineInterface, style: string) => {
  await update($, isPicking, () => false)

  try {
    // The app's own switch, for this session alone: `$.config.set` would write the folder's settings, for every session there.
    const reply = await $.mcp.call('ccd_session_mgmt', 'set_session_output_style', { session_id: 'self', style })
    const said = JSON.stringify(reply.content)
    $.ui.log(`style ${style}: ${said}`)
    $.ui.toast(reply.isError === true ? `Style not changed: ${said.slice(0, 160)}` : `${style} replies from your next message`)
    $.ui.invalidate('ui.render')
  } catch (error) {
    $.ui.toast(`Style not changed: ${String(error).slice(0, 160)}`)
  }
}

const stop = async ($: EngineInterface, why?: string) => {
  await update($, keep, k => ({ ...k, until: null }), { lasts: 'transcript' })
  await shareKeep($, { until: null, pingedAt: (await read($, keep)).pingedAt })
  await release($)

  if (why !== undefined) {
    $.ui.toast(why)
  }
}

const start = async ($: EngineInterface, span: number): Promise<string> => {
  const cache = (await $.session.usage()).promptCache

  if (cache?.ttl === '5m') {
    return 'This session caches for 5 minutes only, so keeping it warm would cost more than it saves.'
  }
  const at = await $.clock.now()
  const ends = await expiry($)

  if (ends === null) {
    return 'Keep not turned on: nothing is cached here yet. Turn it on after the next reply.'
  }

  if (ends <= at) {
    return `Too late to keep: the cache went cold ${showSpan(at - ends)} ago. Your next message warms it again, then turn Keep on.`
  }
  const kept = Math.min(span, LONGEST)
  const until = at + kept
  await update($, keep, k => ({ ...k, until, span: kept }), { lasts: 'transcript' })
  await shareKeep($, { until, pingedAt: (await read($, keep)).pingedAt })

  return (await holdOpen($, kept))
    ? `Cache kept warm for ${showSpan(kept)}, also in the background. The computer has to stay awake.`
    : `Cache kept warm for ${showSpan(kept)}, but only while this session is on screen: it couldn't be held open.`
}

let isRenewing = false

const renew = async ($: EngineInterface) => {
  const { until } = await read($, keep)
  const at = await $.clock.now()

  if (until === null || isRenewing) {
    return
  }

  if (at >= until) {
    return stop($)
  }
  const ends = await expiry($)

  if (ends === null || ends - at > MARGIN || ends >= until) {
    return
  }

  if (ends <= at) {
    return stop($, 'The cache expired before it could be renewed: this computer or session was asleep.')
  }
  isRenewing = true

  try {
    const reply = await $.model.fork({ prompt: 'Reply with the single word ok.' })

    if (reply.isAnswered) {
      const isHit = reply.usage.cache_read_input_tokens > reply.usage.cache_creation_input_tokens
      $.ui.log(`cache renewed, ${isHit ? 'read from cache' : 'written again'}`)
      await update($, keep, k => ({ ...k, pingedAt: at }), { lasts: 'transcript' })
      await shareKeep($, { until, pingedAt: at })

      if (!isHit) {
        await stop($, 'Keep stopped: the cache was already gone.')
      }
    }
  } finally {
    isRenewing = false
  }
}

const refile = async ($: EngineInterface) => {
  try {
    const at = await read($, desk)
    const filed = await fileSession($, at, sectionFor(await read($, steps), at.status))
    await update($, desk, d => ({ ...d, ...filed }), { lasts: 'transcript' })
  } catch (error) {
    $.ui.log(`not filed: ${String(error)}`)
  }
}

const tickBuilt = async ($: EngineInterface) => {
  const waiting = (await read($, steps)).find(step => !step.isDone && step.build !== undefined)

  if (waiting?.build === undefined || !(await isBuilt($, waiting.build))) {
    return
  }
  await update($, steps, list => applyFound(list, { add: [], done: [waiting.id] }), { lasts: 'transcript' })
  await refile($)
}

const collect = async ($: EngineInterface, message: string, reply: string) => {
  try {
    await tickBuilt($)
    const open = (await read($, steps)).filter(step => !step.isDone)
    const found = await findSteps($, open, await read($, desk), message, reply)
    await update($, steps, list => applyFound(list, found), { lasts: 'transcript' })
    await update($, desk, d => ({ ...d, status: found.status, note: found.note }), { lasts: 'transcript' })

    // Asked for again, so there is newer work for it to carry.
    if ((await read($, steps)).some(step => !step.isDone && isRebuild(step)) && /\b(nrs|rebuild)/i.test(reply)) {
      const build = await readBuild($)
      await update($, steps, list => list.map(step => (build !== undefined && !step.isDone && isRebuild(step) ? { ...step, build } : step)), { lasts: 'transcript' })
    }
  } catch (error) {
    $.ui.log(`no steps read: ${String(error)}`)
  }
  await refile($)
}

const leave = async ($: EngineInterface) => {
  if (await isPinned($).catch(() => false)) {
    $.ui.toast('Unpin this session first: the app keeps pinned ones out of the archive')

    return
  }
  await update($, desk, d => ({ ...d, isLeaving: true }), { lasts: 'transcript' })
  await stop($)
  $.ui.toast('Archives within a minute of you leaving this session')
}

const outputStyle = async ($: EngineInterface) => {
  const row = (await $.config.list()).find(one => one.key === 'outputStyle')

  return { style: String(row?.value ?? 'default'), styles: row !== undefined && 'options' in row ? (row.options as readonly string[]) : [] }
}

const isApp = async ($: EngineInterface) => (await $.session.surfaces()).some(s => s === 'desktop' || s === 'mobile')

/** What the steps button says; '' when nothing is open and the session is under way. */
const standing = async ($: EngineInterface) => {
  const open = (await read($, steps)).filter(step => !step.isDone).length
  const { status } = await read($, desk)

  return open > 0 ? `${open} ${open === 1 ? 'step' : 'steps'} open` : { active: '', waiting: 'On hold', parked: 'Parked', finished: 'Looks finished' }[status]
}

export const register: Register = on => {
  let message = ''
  registerIssues(on)
  registerWarm(on)

  on('session.start', async ($, e, next) => {
    await $.command.register({ name: 'keep', description: 'Keep the prompt cache warm: /keep 2h, or /keep off' })
    await $.command.register({ name: 'steps', description: 'Open steps panel; /steps <text> adds one' })
    await $.command.register({ name: 'issues', description: "This repo's open issues; /issues <words> searches, /issues 12 opens one" })
    await $.command.register({ name: 'warm', description: 'Sessions whose prompt cache is still warm, and for how long' })
    const { until } = await read($, keep)
    const at = await $.clock.now()

    // The process is new, so the task that held the last one open is gone.
    $.clock.after(0, async () => {
      if ((await $.session.usage()).promptCache?.expiresAt === undefined) {
        const end = await readOwnEnd($)
        await update($, savedEnd, () => end)
      }

      if (until === null || until <= at) {
        return
      }
      const ends = await expiry($)

      if (ends !== null && ends > at) {
        await holdOpen($, until - at)
      } else {
        await stop($, 'Keep is off: the cache went cold while this session was closed.')
      }
    })
    $.clock.every(MINUTE, async () => {
      const at = await $.clock.now()
      await update($, now, () => at)
      await renew($)
      await refreshWarm($).catch(error => $.ui.log(`warm sessions not read: ${String(error)}`))
      await tickBuilt($).catch(error => $.ui.log(`rebuild not checked: ${String(error)}`))

      if ((await read($, desk)).isLeaving) {
        await archiveSession($).catch(error => $.ui.log(`not archived: ${String(error)}`))
      }
    })

    return next(e)
  })

  on('command.run', { command: 'keep' }, async ($, e) => {
    const asked = e.args.trim().toLowerCase()

    if (asked === 'off' || asked === 'stop') {
      await stop($)

      return { text: 'Keep is off.' }
    }
    const span = asked === '' ? 2 * HOUR : parseSpan(asked)

    return { text: span === null ? 'Say how long: /keep 2h, /keep 90m, or /keep off.' : await start($, span) }
  })

  on('command.run', { command: 'steps' }, async ($, e) => {
    const text = e.args.trim()

    if (text !== '') {
      await update($, steps, list => applyFound(list, { add: [{ kind: 'do', text }], done: [] }), { lasts: 'transcript' })
      $.clock.after(0, () => refile($))

      return { text: `Added: ${text}` }
    }
    await $.ui.open({ id: PANE, title: 'Open steps' })

    return { text: 'Open steps panel opened.' }
  })

  on('prompt.submit', async ($, e, next) => {
    if (e.isMeta !== true) {
      message = e.text

      if ((await read($, desk)).isLeaving) {
        await update($, desk, d => ({ ...d, isLeaving: false }), { lasts: 'transcript' })
      }
    }

    return next(e)
  })

  on('turn.complete', async ($, e, next) => {
    if (e.agentId === undefined && e.reason === 'answer' && e.answer.length > 20 && (await isApp($))) {
      const said = message
      message = ''
      // On a timer, so the turn ends without waiting for it.
      $.clock.after(0, () => collect($, said, e.answer))
    }

    return next(e)
  })

  on('ui.render', { component: 'AbovePrompt' }, async ($, e, next) => {
    if (e.props.hasSurvey) {
      return next(e)
    }
    await read($, now)
    // The desktop app has the button under the message box, a line the phone app doesn't draw.
    const stands = e.surface === 'desktop' ? '' : await standing($)
    const { until, span = 0 } = await read($, keep)
    const at = await $.clock.now()
    const ends = await expiry($)

    const { Box, Button, Select, Text } = $.ui.resolve(e)

    if (await read($, isPicking)) {
      const { style, styles } = await outputStyle($)

      return (
        <Box gap="sm" alignItems="center" flexWrap="wrap">
          <Text dimColor>Reply style</Text>
          {styles.map(one => (
            <Button key={`style-${one}`} label={one === style ? `${one} ✓` : one} onPress={() => pickStyle($, one)} />
          ))}
          <Button key="style-close" label="Close" dimColor onPress={() => update($, isPicking, () => false)} />
        </Box>
      )
    }

    if (stands === '' && ends === null) {
      return next(e)
    }
    const cache = until !== null ? `Cache kept, ${showSpan(until - at)} left` : ends === null ? '' : ends > at ? `Cache warm for ${showSpan(ends - at)}` : 'Cache cold'

    return (
      <Box gap="sm" alignItems="center" justifyContent="space-between">
        <Box gap="sm" alignItems="center">
          {stands !== '' && (
            <Button key="steps" label={stands} onPress={() => $.ui.open({ id: PANE, title: 'Open steps' })} />
          )}
        </Box>
        <Box gap="sm" alignItems="center">
          {cache !== '' && <Button key="warm" label={cache} dimColor onPress={() => openWarm($)} />}
          {(until !== null || (ends !== null && ends > at)) && (
            <Select
              key="keep"
              label="Keep"
              value={until === null ? 'off' : String(span)}
              options={[
                { value: 'off', label: 'Off' },
                ...[...new Set(until === null ? SPANS : [...SPANS, span])].sort((a, b) => a - b).map(ms => ({ value: String(ms), label: showSpan(ms) })),
              ]}
              onSelect={async value => (value === 'off' ? stop($) : $.ui.toast(await start($, Number(value))))}
            />
          )}
        </Box>
      </Box>
    )
  })

  // The line under the message box, at its right end, always there; the styles themselves open in the row above it, which has the room.
  on('ui.render', { component: 'SessionMode' }, async ($, e, next) => {
    if (e.surface !== 'desktop') {
      return next(e)
    }
    await read($, now)
    const { style, styles } = await outputStyle($)
    const stands = await standing($)
    const { Box, Button } = $.ui.resolve(e)

    return (
      <Box gap="sm" alignItems="center">
        {await next(e)}
        <Button key="steps" label={stands === '' ? 'Steps' : stands} dimColor={stands === ''} onPress={() => $.ui.open({ id: PANE, title: 'Open steps' })} />
        <Button key="issues" label="Issues" dimColor onPress={() => openIssues($)} />
        {styles.length > 0 && <Button key="style" label={`Style: ${style}`} dimColor onPress={() => update($, isPicking, isOpen => !isOpen)} />}
      </Box>
    )
  })

  on('ui.render', { component: 'Pane', requestId: PANE }, async ($, e) => {
    const { Box, Button, Text } = $.ui.resolve(e)
    const list = await read($, steps)
    const open = list.filter(step => !step.isDone)
    const done = list.filter(step => step.isDone)
    const isShown = await read($, isDoneShown)
    const { status, note, isLeaving } = await read($, desk)
    const mark = async (id: number, isDone: boolean) => {
      // Brought back by hand, a rebuild is no longer ticked off from the running system.
      await update($, steps, all => all.map(({ build, ...step }) => (step.id === id ? { ...step, isDone } : build === undefined ? step : { ...step, build })), { lasts: 'transcript' })
      await refile($)
    }
    const groups = [
      { title: 'Do', of: open.filter(step => (step.kind ?? 'do') === 'do') },
      { title: 'Decide', of: open.filter(step => step.kind === 'decide') },
      { title: 'Test', of: open.filter(step => step.kind === 'test') },
    ].filter(group => group.of.length > 0)

    return (
      <Box flexDirection="column" gap="lg">
        {(status !== 'active' || isLeaving) && (
          <Box flexDirection="column" gap="sm">
            <Text bold>{isLeaving ? 'Archives when you leave' : { active: '', waiting: 'On hold', parked: 'Parked', finished: 'Looks finished' }[status]}</Text>
            {note !== '' && <Text dimColor>{note}</Text>}
            <Box gap="sm">
              {isLeaving ? (
                <Button key="stay" label="Cancel" onPress={() => update($, desk, d => ({ ...d, isLeaving: false }), { lasts: 'transcript' })} />
              ) : (
                [
                  status !== 'waiting' && <Button key="archive" label="Archive" onPress={() => leave($)} />,
                  <Button
                    key="active"
                    label="Still going"
                    dimColor
                    onPress={async () => {
                      await update($, desk, d => ({ ...d, status: 'active' as const, note: '' }), { lasts: 'transcript' })
                      await refile($)
                    }}
                  />,
                ]
              )}
            </Box>
          </Box>
        )}
        {open.length === 0 && <Text dimColor>Nothing left for you here</Text>}
        {groups.map(group => (
          <Box flexDirection="column" gap="sm">
            <Text bold>{group.title}</Text>
            {group.of.map(step => (
              <Box justifyContent="space-between" alignItems="center" gap="sm">
                <Box flexShrink={1}>
                  <Text>{step.text}</Text>
                </Box>
                <Button key={`done-${step.id}`} label="Done" onPress={() => mark(step.id, true)} />
              </Box>
            ))}
          </Box>
        ))}
        {done.length > 0 && (
          <Box flexDirection="column" gap="sm">
            <Box>
              <Button key="done" label={`${isShown ? 'Hide' : 'Show'} ${done.length} done`} dimColor onPress={() => update($, isDoneShown, shown => !shown)} />
            </Box>
            {isShown && done.map(step => (
              <Box justifyContent="space-between" alignItems="center" gap="sm">
                <Box flexShrink={1}>
                  <Text dimColor>{step.text}</Text>
                </Box>
                <Button key={`undo-${step.id}`} label="Undo" dimColor onPress={() => mark(step.id, false)} />
              </Box>
            ))}
          </Box>
        )}
      </Box>
    )
  })
}
