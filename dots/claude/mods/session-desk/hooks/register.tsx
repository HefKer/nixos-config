import { atom, read, update } from 'claude-code'
import type { EngineInterface, Register } from 'claude-code'

import type { Keep, Step } from '../types'
import { applyFound, findSteps } from './steps'

const PANE = 'session-desk'
const MINUTE = 60_000
const HOUR = 60 * MINUTE
const LONGEST = 8 * HOUR
// How long before the cache expires a request renews it: room for a few failed tries.
const MARGIN = 5 * MINUTE

const steps = atom({ plugin: 'session-desk', key: 'steps' } as const, [] as Step[], { shape: 'steps-1' })
const keep = atom({ plugin: 'session-desk', key: 'keep' } as const, { until: null, pingedAt: 0 } as Keep, { shape: 'keep-1' })
// Moves once a minute, so what shows a time left is drawn again.
const now = atom({ plugin: 'session-desk', key: 'now' } as const, 0)

/** `2h`, `90m`, `1h30m` or `1.5h` in milliseconds; null for anything else. */
export const parseSpan = (text: string): number | null => {
  const [, hours, minutes] = /^(?:(\d+(?:\.\d+)?)\s*h)?\s*(?:(\d+)\s*m)?$/.exec(text.trim().toLowerCase()) ?? []
  const span = Number(hours ?? 0) * HOUR + Number(minutes ?? 0) * MINUTE

  return span > 0 ? span : null
}

export const showSpan = (ms: number): string => {
  const minutes = Math.max(0, Math.round(ms / MINUTE))

  return minutes < 60 ? `${minutes}m` : `${Math.floor(minutes / 60)}h${minutes % 60 === 0 ? '' : ` ${minutes % 60}m`}`
}

const expiry = async ($: EngineInterface) => {
  const cache = (await $.session.usage()).promptCache
  const { pingedAt } = await read($, keep)

  return cache?.expiresAt === undefined ? null : Math.max(cache.expiresAt, pingedAt === 0 ? 0 : pingedAt + HOUR)
}

const stop = async ($: EngineInterface, why?: string) => {
  await update($, keep, k => ({ ...k, until: null }), { lasts: 'transcript' })

  if (why !== undefined) {
    $.ui.toast(why)
  }
}

const start = async ($: EngineInterface, span: number): Promise<string> => {
  const cache = (await $.session.usage()).promptCache

  if (cache?.ttl === '5m') {
    return 'This session caches for 5 minutes only, so keeping it warm would cost more than it saves.'
  }
  const until = (await $.clock.now()) + Math.min(span, LONGEST)
  await update($, keep, k => ({ ...k, until }), { lasts: 'transcript' })

  return `Cache kept warm for ${showSpan(Math.min(span, LONGEST))}. Leave this session on screen, or turn on Remote Control: the app pauses hidden sessions after 30 minutes.`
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

      if (!isHit) {
        await stop($, 'Keep stopped: the cache was already gone.')
      }
    }
  } finally {
    isRenewing = false
  }
}

const collect = async ($: EngineInterface, message: string, reply: string) => {
  try {
    const open = (await read($, steps)).filter(step => !step.isDone)
    const found = await findSteps($, open, message, reply)

    if (found.add.length + found.done.length > 0) {
      await update($, steps, list => applyFound(list, found), { lasts: 'transcript' })
    }
  } catch (error) {
    $.ui.log(`no steps read: ${String(error)}`)
  }
}

const isApp = async ($: EngineInterface) => (await $.session.surfaces()).some(s => s === 'desktop' || s === 'mobile')

export const register: Register = on => {
  let message = ''

  on('session.start', async ($, e, next) => {
    await $.command.register({ name: 'keep', description: 'Keep the prompt cache warm: /keep 2h, or /keep off' })
    await $.command.register({ name: 'steps', description: 'Open steps panel; /steps <text> adds one' })
    $.clock.every(MINUTE, async () => {
      const at = await $.clock.now()
      await update($, now, () => at)
      await renew($)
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
      await update($, steps, list => applyFound(list, { add: [text], done: [] }), { lasts: 'transcript' })

      return { text: `Added: ${text}` }
    }
    await $.ui.open({ id: PANE, title: 'Open steps' })

    return { text: 'Open steps panel opened.' }
  })

  on('prompt.submit', ($, e, next) => {
    if (e.isMeta !== true) {
      message = e.text
    }

    return next(e)
  })

  on('turn.complete', async ($, e, next) => {
    if (e.agentId === undefined && e.reason === 'answer' && e.answer.length > 80 && (await isApp($))) {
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
    const open = (await read($, steps)).filter(step => !step.isDone).length
    const { until } = await read($, keep)
    const at = await $.clock.now()
    const ends = await expiry($)

    if (open === 0 && ends === null) {
      return next(e)
    }
    const { Box, Button, Text } = $.ui.resolve(e)
    const cache = until !== null ? `Cache kept, ${showSpan(until - at)} left` : ends === null ? '' : ends > at ? `Cache warm for ${showSpan(ends - at)}` : 'Cache cold'

    return (
      <Box gap="sm" alignItems="center" justifyContent="space-between">
        <Box gap="sm" alignItems="center">
          {open > 0 && (
            <Button key="steps" label={`${open} ${open === 1 ? 'step' : 'steps'} open`} onPress={() => $.ui.open({ id: PANE, title: 'Open steps' })} />
          )}
        </Box>
        <Box gap="sm" alignItems="center">
          <Text dimColor>{cache}</Text>
          {until !== null ? (
            <Button key="stop" label="Stop" onPress={() => stop($)} />
          ) : (
            ends !== null && ends > at && <Button key="keep" label="Keep 2h" onPress={async () => $.ui.toast(await start($, 2 * HOUR))} />
          )}
        </Box>
      </Box>
    )
  })

  on('ui.render', { component: 'Pane', requestId: PANE }, async ($, e) => {
    const { Box, Button, Text } = $.ui.resolve(e)
    const list = await read($, steps)
    const open = list.filter(step => !step.isDone)
    const done = list.filter(step => step.isDone)
    const mark = (id: number, isDone: boolean) => update($, steps, all => all.map(step => (step.id === id ? { ...step, isDone } : step)), { lasts: 'transcript' })

    return (
      <Box flexDirection="column" gap="lg">
        <Box flexDirection="column" gap="sm">
          <Text bold>To do</Text>
          {open.length === 0 && <Text dimColor>Nothing left for you here</Text>}
          {open.map(step => (
            <Box justifyContent="space-between" alignItems="center" gap="sm">
              <Box flexShrink={1}>
                <Text>{step.text}</Text>
              </Box>
              <Button key={`done-${step.id}`} label="Done" onPress={() => mark(step.id, true)} />
            </Box>
          ))}
        </Box>
        {done.length > 0 && (
          <Box flexDirection="column" gap="sm">
            <Text bold>Done</Text>
            {done.map(step => (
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
