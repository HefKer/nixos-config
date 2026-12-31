import { expect, mock, test } from 'claude-code/testing'
import type { On } from 'claude-code'

import { parseSpan } from './register'
import { applyFound, isRebuild, parseFound, sectionFor } from './steps'
import { showSpan } from './warm'

const MINUTE = 60_000
const TYPED = { origin: { kind: 'composer' }, presentation: { isFullscreen: false, columns: 80 } } as const
const usage = (read: number, written: number) => ({ input_tokens: 1, output_tokens: 1, cache_read_input_tokens: read, cache_creation_input_tokens: written })
const PANE_PROPS = { title: 'Open steps', isFocused: false, bodyColumns: 40, placement: 'dock', scroll: { offset: 0, bodyRows: 40 }, view: {} } as const

const world = (on: On, cache: { expiresAt: number; ttl: '5m' | '1h' }, read = 100) => {
  const seen = { forks: 0, toasts: [] as string[], tools: [] as string[], styles: [] as unknown[], moves: [] as unknown[], archives: 0, group: null as { name: string } | null, isOnScreen: true, isBuilt: false, isRestarted: false, scan: '' }
  const clock = mock.clock(on)
  on('command.register', (_, e) => ({ value: { command: e.name } }))
  on('session.start', (_, e) => ({ cwd: e.cwd }))
  on('session.surfaces', () => ({ value: ['desktop'] }))
  on('session.usage', () => ({ value: { startedAt: 0, context: { window: 100 }, rateLimits: [], ...(seen.isRestarted ? {} : { promptCache: { isWarm: true, ...cache } }) } }))
  on('session.id', () => ({ value: 's' }))
  on('config.list', () => ({ value: [{ key: 'outputStyle', label: 'Output style', kind: 'choice', value: 'default', options: ['default', 'Concise'], provider: { plugin: 'engine', tier: 'core' }, isLocked: false }] }) as never)
  on('tool.call', (_, e) => {
    seen.tools.push(e.tool === 'TaskStop' ? `TaskStop ${e.task_id}` : e.tool)

    return { result: { backgroundTaskId: 'b1' }, text: '' } as never
  })
  on('mcp.call', (_, e) => {
    const reply = (value: unknown, isError = false) => ({ value: { content: [{ type: 'text', text: JSON.stringify(value) }], isError } }) as never
    const args = (e.args ?? {}) as { section_id?: string }

    if (e.tool === 'get_session') {
      return reply({ group: seen.group, pinned: false })
    }

    if (e.tool === 'list_sections') {
      return reply([{ id: 'w', name: 'Waiting on me' }, { id: 'l', name: 'Later' }])
    }

    if (e.tool === 'move_sessions') {
      seen.moves.push(args.section_id)
      seen.group = args.section_id === 'w' ? { name: 'Waiting on me' } : args.section_id === 'l' ? { name: 'Later' } : null

      return reply('ok')
    }

    if (e.tool === 'archive_session') {
      seen.archives += 1

      return reply('on screen', seen.isOnScreen)
    }
    seen.styles.push(e)

    return reply('ok')
  })
  on('ui.toast', (_, e) => {
    seen.toasts.push(e.text)

    return { value: undefined }
  })
  on('process.run', (_, e) => {
    if (e.argv[0] === 'bash') {
      return { value: { exitCode: 0, stdout: seen.scan, stderr: '' } } as never
    }
    const isCheck = e.argv.length > 3

    return { value: { exitCode: isCheck && !seen.isBuilt ? 1 : 0, stdout: isCheck ? '' : '/nix/store/old\nabc123\n', stderr: '' } } as never
  })
  on('model.fork', () => {
    seen.forks += 1

    return { value: { isAnswered: true, text: 'ok', usage: usage(read, 100 - read), model: 'm' } }
  })

  return { clock, seen }
}

test('spans', () => {
  expect([parseSpan('2h'), parseSpan('90m'), parseSpan('1h30m'), parseSpan('1.5h')]).toEqual([120, 90, 90, 90].map(m => m * MINUTE))
  expect([parseSpan('soon'), parseSpan(''), parseSpan('0h')]).toEqual([null, null, null])
  expect([showSpan(50 * MINUTE), showSpan(60 * MINUTE), showSpan(95 * MINUTE)]).toEqual(['50m', '1h', '1h 35m'])
})

test('found steps join the list once, and finished ones leave it', () => {
  const rebuild = { id: 1, text: 'Rebuild', isDone: false }
  const list = applyFound([rebuild], { add: [{ kind: 'do', text: 'Run `nrs` again' }, { kind: 'test', text: 'Open the chest' }], done: [] })
  expect(list.map(s => s.text)).toEqual(['Rebuild', 'Open the chest'])
  expect(applyFound(list, { add: [], done: [1] }).filter(s => !s.isDone).map(s => s.id)).toEqual([2])
  expect(isRebuild({ text: 'Rebuild the lenovo' })).toBe(false)
  expect(parseFound('{"add": [{"kind": "decide", "text": "none"}, {"kind": "odd", "text": "Restart"}], "done": [], "status": "parked", "note": "#5"}')).toEqual({ add: [{ kind: 'do', text: 'Restart' }], done: [], status: 'parked', note: '#5' })
  expect(parseFound('no json').add).toEqual([])
})

test('the section follows the open steps and the status', () => {
  const open = [{ id: 1, text: 'x', isDone: false }]
  expect([sectionFor(open, 'active'), sectionFor(open, 'parked'), sectionFor([], 'waiting'), sectionFor([], 'finished'), sectionFor([], 'active')]).toEqual(['Waiting on me', 'Later', 'Later', null, null])
})

test('/keep 2h renews an hour cache once, then lets go', async ($, on) => {
  const { clock, seen } = world(on, { expiresAt: 60 * MINUTE, ttl: '1h' })
  await $.session.start({ cwd: '/', surface: 'desktop', isInteractive: true })
  await $.command.run({ command: 'keep', args: '1h30m', ...TYPED })
  expect(seen.tools).toEqual(['Bash'])
  await clock.advance(50 * MINUTE)
  expect(seen.forks).toBe(0)
  await clock.advance(10 * MINUTE)
  expect(seen.forks).toBe(1)
  await clock.advance(180 * MINUTE)
  expect(seen.forks).toBe(1)
  expect(seen.tools).toEqual(['Bash', 'TaskStop b1'])
  expect(seen.toasts).toEqual([])
})

test('without /keep nothing is sent, and a cold cache or a 5 minute one stops it', async ($, on) => {
  const { clock, seen } = world(on, { expiresAt: 60 * MINUTE, ttl: '1h' }, 0)
  await $.session.start({ cwd: '/', surface: 'desktop', isInteractive: true })
  await clock.advance(58 * MINUTE)
  expect(seen.forks).toBe(0)
  await $.command.run({ command: 'keep', args: '4h', ...TYPED })
  await clock.advance(60 * MINUTE)
  expect(seen.forks).toBe(1)
  expect(seen.toasts.length).toBe(1)
})

test('a 5 minute cache is refused', async ($, on) => {
  const { clock, seen } = world(on, { expiresAt: 5 * MINUTE, ttl: '5m' })
  await $.session.start({ cwd: '/', surface: 'desktop', isInteractive: true })
  expect((await $.command.run({ command: 'keep', args: '', ...TYPED })).text).toMatch(/5 minutes only/)
  await clock.advance(10 * MINUTE)
  expect(seen.forks).toBe(0)
})

test('Keep says it is too late once the cache is cold, and that nothing is cached yet', async ($, on) => {
  const { clock, seen } = world(on, { expiresAt: 60 * MINUTE, ttl: '1h' })
  await $.session.start({ cwd: '/', surface: 'desktop', isInteractive: true })
  await clock.advance(100 * MINUTE)
  expect((await $.command.run({ command: 'keep', args: '6h', ...TYPED })).text).toMatch(/Too late.*cold 40m ago/)
  seen.isRestarted = true
  expect((await $.command.run({ command: 'keep', args: '6h', ...TYPED })).text).toMatch(/nothing is cached here yet/)
  expect(seen.tools).toEqual([])
})

test('after a restart the saved conversation says whether the cache is warm', async ($, on) => {
  const { clock, seen } = world(on, { expiresAt: 0, ttl: '1h' })
  seen.isRestarted = true
  seen.scan = [
    JSON.stringify({ app: 'local_s', id: 's', title: 'This', isArchived: false }),
    JSON.stringify({ id: 's', title: null, from: 'claude-desktop', cwd: '/', at: new Date(0).toISOString(), isShort: false, tokens: 1 }),
  ].join('\n')
  await clock.advance(20 * MINUTE)
  await $.session.start({ cwd: '/', surface: 'desktop', isInteractive: true })
  await clock.advance(1)
  expect((await $.command.run({ command: 'keep', args: '2h', ...TYPED })).text).toMatch(/kept warm for 2h/)
  await clock.advance(39 * MINUTE)
  expect(seen.forks).toBe(1)
})

test('a step is ticked off in the panel, and brought back', async ($, on) => {
  const { seen } = world(on, { expiresAt: 60 * MINUTE, ttl: '1h' })
  on('ui.render', { component: 'SessionMode' }, ($, e) => {
    const { Text } = $.ui.resolve(e)

    return <Text>{e.props.modes.join(' & ')}</Text>
  })
  await $.command.run({ command: 'steps', args: 'Run the rebuild', ...TYPED })
  const row = await $.ui.mount({ plugin: 'session-desk', component: 'AbovePrompt', surface: 'desktop', props: { hasSurvey: false } as never })
  expect(await row.find({ type: 'Button', key: 'steps' })).toBeUndefined()
  const phone = await $.ui.mount({ plugin: 'session-desk', component: 'AbovePrompt', surface: 'mobile', props: { hasSurvey: false } as never })
  expect(await phone.find({ type: 'Button', text: /1 step open/ })).toBeDefined()
  const foot = await $.ui.mount({ plugin: 'session-desk', component: 'SessionMode', surface: 'desktop', props: { modes: ['focus'] } })
  expect(await foot.find({ type: 'Button', text: /1 step open/ })).toBeDefined()
  expect(await row.find({ type: 'Select', key: 'keep' })).toBeDefined()
  const pane = await $.ui.mount({ plugin: 'session-desk', component: 'Pane', requestId: 'session-desk', surface: 'desktop', props: PANE_PROPS })
  await pane.press({ key: 'done-1' })
  expect(await pane.find({ type: 'Text', text: /Nothing left/ })).toBeDefined()
  expect(await foot.find({ type: 'Button', text: /^Steps$/ })).toBeDefined()
  expect(await pane.find({ type: 'Button', key: 'undo-1' })).toBeUndefined()
  await pane.press({ key: 'done' })
  await pane.press({ key: 'undo-1' })
  expect(await pane.find({ type: 'Button', key: 'done-1' })).toBeDefined()
  await row.select({ key: 'keep', value: String(240 * MINUTE) })
  expect(await row.find({ type: 'Button', text: /Cache kept, 4h left/ })).toBeDefined()
  await row.select({ key: 'keep', value: 'off' })
  expect(await row.find({ type: 'Button', text: /Cache warm for 1h/ })).toBeDefined()
  expect(await foot.find({ type: 'Text', text: /focus/ })).toBeDefined()
  await foot.press({ key: 'style' })
  await row.press({ key: 'style-Concise' })
  expect(JSON.stringify(seen.styles)).toMatch(/set_session_output_style.*Concise/)
  expect(await foot.find({ type: 'Button', text: /Style: default/ })).toBeDefined()
  expect(await row.find({ type: 'Button', key: 'style-Concise' })).toBeUndefined()
})

const FOUND = { add: [{ kind: 'do', text: 'Run `nrs`' }, { kind: 'test', text: 'Open the chest' }], done: [], status: 'active', note: '' }
const endTurn = { answer: 'Built it. Run `nrs` to rebuild, then open the chest.', reason: 'answer', isAborted: false, durationMs: 1, turnId: 't' } as never

test('a reply files the session, a rebuild ticks itself off, and one moved by hand stays put', async ($, on) => {
  const { clock, seen } = world(on, { expiresAt: 600 * MINUTE, ttl: '1h' })
  on('turn.complete', () => ({ text: '' }) as never)
  on('model.complete', () => ({ value: { isAnswered: true, text: JSON.stringify(FOUND), usage: usage(0, 0) } }) as never)
  await $.session.start({ cwd: '/', surface: 'desktop', isInteractive: true })
  await $.turn.complete(endTurn)
  await clock.advance(1)
  expect(seen.moves).toEqual(['w'])
  const pane = await $.ui.mount({ plugin: 'session-desk', component: 'Pane', requestId: 'session-desk', surface: 'desktop', props: PANE_PROPS })
  await clock.advance(2 * MINUTE)
  expect(await pane.find({ type: 'Button', key: 'done-1' })).toBeDefined()
  seen.isBuilt = true
  await clock.advance(2 * MINUTE)
  expect(await pane.find({ type: 'Button', key: 'done-1' })).toBeUndefined()
  seen.group = { name: 'Jarvis' }
  await pane.press({ key: 'done-2' })
  expect(seen.moves).toEqual(['w'])
})

test('Archive waits until the session is off screen', async ($, on) => {
  const { clock, seen } = world(on, { expiresAt: 600 * MINUTE, ttl: '1h' })
  on('turn.complete', () => ({ text: '' }) as never)
  on('model.complete', () => ({ value: { isAnswered: true, text: JSON.stringify({ ...FOUND, add: [], status: 'parked', note: 'Logged in #533' }), usage: usage(0, 0) } }) as never)
  await $.session.start({ cwd: '/', surface: 'desktop', isInteractive: true })
  await $.turn.complete(endTurn)
  await clock.advance(1)
  expect(seen.moves).toEqual(['l'])
  await clock.advance(3 * MINUTE)
  expect(seen.archives).toBe(0)
  const pane = await $.ui.mount({ plugin: 'session-desk', component: 'Pane', requestId: 'session-desk', surface: 'desktop', props: PANE_PROPS })
  expect(await pane.find({ type: 'Text', text: /#533/ })).toBeDefined()
  await pane.press({ key: 'archive' })
  await clock.advance(2 * MINUTE)
  expect(seen.archives).toBe(2)
  await pane.press({ key: 'stay' })
  await clock.advance(2 * MINUTE)
  expect(seen.archives).toBe(2)
})
