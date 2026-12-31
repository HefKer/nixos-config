import { expect, mock, test } from 'claude-code/testing'

import { joinSessions } from './warm'

const MINUTE = 60_000
const NOW = Date.parse('2026-12-31T12:00:00Z')
const ago = (minutes: number) => new Date(NOW - minutes * MINUTE).toISOString()
const app = (id: string, isArchived = false) => ({ app: `local_${id}`, id, title: `Title ${id}`, isArchived })
const turn = (id: string, minutes: number, more = {}) => ({ id, title: null, from: 'claude-desktop', cwd: '/home/me/nixos', at: ago(minutes), isShort: false, tokens: 164_000, ...more })
const lines = (...all: object[]) => all.map(one => JSON.stringify(one)).join('\n')

const OUTPUT = lines(
  app('a'), app('b'), app('c'), app('old', true),
  turn('a', 5), turn('b', 50), turn('c', 200), turn('old', 1), turn('cleared', 1),
  turn('term', 10, { from: 'cli', title: 'In a terminal' }), turn('short', 6, { from: 'cli', isShort: true }), turn('yesterday', 1500, { from: 'cli' }),
)

test('sessions come first to go cold first, without archived, cleared or older ones', () => {
  const found = joinSessions(OUTPUT, { c: { until: NOW + 60 * MINUTE, pingedAt: NOW - 20 * MINUTE } }, NOW)
  expect(found.map(one => [one.title, (one.ends - NOW) / MINUTE])).toEqual([['nixos', -1], ['Title b', 10], ['Title c', 40], ['In a terminal', 50], ['Title a', 55]])
})

test('/warm groups them, folds the cold ones and opens one', async ($, on) => {
  const clock = mock.clock(on, { now: NOW })
  const ran: (readonly string[])[] = []
  const store = new Map<string, unknown>([['keep:gone', { until: null, pingedAt: 0 }], ['keep:a', { until: NOW + 120 * MINUTE, pingedAt: 0 }]])
  on('session.id', () => ({ value: 'a' }))
  on('store.keys', () => ({ value: [...store.keys()] }))
  on('store.get', (_, e) => ({ value: store.get(e.key) }) as never)
  on('store.delete', (_, e) => {
    store.delete(e.key)

    return { value: undefined }
  })
  on('ui.open', () => ({ value: { isPlaced: true } }) as never)
  on('process.run', (_, e) => {
    ran.push(e.argv)

    return { value: { exitCode: 0, stdout: OUTPUT, stderr: '' } } as never
  })
  await $.command.run({ command: 'warm', args: '', origin: { kind: 'composer' }, presentation: { isFullscreen: false, columns: 80 } })
  await clock.advance(1)
  const props = { title: 'Warm sessions', isFocused: false, bodyColumns: 40, placement: 'dock', scroll: { offset: 0, bodyRows: 40 }, view: {} } as const
  const pane = await $.ui.mount({ plugin: 'session-desk', component: 'Pane', requestId: 'session-warm', surface: 'desktop', props })
  expect(await pane.find({ type: 'Text', text: /Going cold soon/ })).toBeDefined()
  expect(await pane.find({ type: 'Text', text: /kept, 2h left · 164k tokens · this session/ })).toBeDefined()
  expect(await pane.find({ type: 'Button', key: 'open-a' })).toBeUndefined()
  expect(await pane.find({ type: 'Button', key: 'open-term' })).toBeUndefined()
  expect(await pane.find({ type: 'Text', text: /Title c/ })).toBeUndefined()
  await pane.press({ key: 'cold' })
  expect(await pane.find({ type: 'Text', text: /Title c/ })).toBeDefined()
  await pane.press({ key: 'open-b' })
  expect(ran.at(-1)).toEqual(['xdg-open', 'claude://claude.ai/epitaxy/local_b'])
  expect([...store.keys()]).toEqual(['keep:a'])
})
