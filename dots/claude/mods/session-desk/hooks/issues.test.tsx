import { expect, mock, test } from 'claude-code/testing'

import { search, trackerFor } from './issues'

const PROJECTS = 'projects:\n  - name: nixos\n    repo: me/nixos-issues\n    match: [homelab]\n  - name: dots\n    repo: me/dots\n'
const LIST = [
  { number: 12, title: 'Fix the bar', labels: ['bug'], url: 'https://github.com/me/nixos-issues/issues/12' },
  { number: 9, title: 'Add a widget to the bar', labels: ['enhancement'], url: 'https://github.com/me/nixos-issues/issues/9' },
]
const PANE_PROPS = { title: 'Issues', isFocused: false, bodyColumns: 40, placement: 'dock', scroll: { offset: 0, bodyRows: 40 }, view: {} } as const

test('the tracker comes from a directory on the path', () => {
  expect([trackerFor('/home/me/nixos/modules', PROJECTS), trackerFor('/home/me/nixos', PROJECTS), trackerFor('/home/me/nixos-old', PROJECTS)]).toEqual(['me/nixos-issues', 'me/nixos-issues', null])
})

test('search takes words in any order, a number or a label', () => {
  const numbers = (query: string, label = 'all') => search(LIST, query, label).map(issue => issue.number)
  expect([numbers('bar fix'), numbers('#9'), numbers('bar'), numbers('', 'bug'), numbers('widget', 'bug')]).toEqual([[12], [9], [12, 9], [12], []])
})

test('/issues lists, searches, opens one and hands it to Claude', async ($, on) => {
  const clock = mock.clock(on)
  const filled: string[] = []
  let lists = 0
  on('ui.render', { component: 'SessionMode' }, ($, e) => {
    const { Text } = $.ui.resolve(e)

    return <Text>{e.props.modes.join(' & ')}</Text>
  })
  on('command.register', (_, e) => ({ value: { command: e.name } }))
  on('config.list', () => ({ value: [] }) as never)
  on('ui.open', () => ({ value: { isPlaced: true } }) as never)
  on('prompt.fill', (_, e) => {
    filled.push(e.text)

    return { isFilled: true } as never
  })
  on('process.run', (_, e) => {
    lists += e.argv[2] === 'list' ? 1 : 0
    const out =
      e.argv[0] === 'sh' ? `/home/me/nixos\n${PROJECTS}` : e.argv[2] === 'list' ? JSON.stringify(LIST) : JSON.stringify({ title: 'Fix the bar', url: LIST[0]?.url, labels: [{ name: 'bug' }], body: 'It is **broken**', comments: [{ author: { login: 'me' }, createdAt: '2026-12-01T00:00:00Z', body: 'still' }] })

    return { value: { exitCode: 0, stdout: out, stderr: '' } } as never
  })
  await $.command.run({ command: 'issues', args: '', origin: { kind: 'composer' }, presentation: { isFullscreen: false, columns: 80 } })
  await clock.advance(1)
  const pane = await $.ui.mount({ plugin: 'session-desk', component: 'Pane', requestId: 'session-issues', surface: 'desktop', props: PANE_PROPS })
  expect(await pane.find({ type: 'Text', text: /2 open in me\/nixos-issues/ })).toBeDefined()
  await pane.input({ key: 'search', text: 'fix', kind: 'change' })
  expect(await pane.find({ type: 'Button', key: 'view-9' })).toBeUndefined()
  await pane.press({ key: 'view-12' })
  expect(await pane.find({ type: 'Markdown', text: /broken[\s\S]*still/ })).toBeDefined()
  await pane.press({ key: 'ask' })
  expect(filled).toEqual(['Read me/nixos-issues#12 (Fix the bar) and '])
  await pane.press({ key: 'back' })
  await pane.input({ key: 'search', text: 'widget', kind: 'submit' })
  expect(await pane.find({ type: 'Text', text: /#9/ })).toBeDefined()
  await pane.press({ key: 'back' })
  expect(await pane.find({ type: 'Button', key: 'view-12' })).toBeDefined()
  const foot = await $.ui.mount({ plugin: 'session-desk', component: 'SessionMode', surface: 'desktop', props: { modes: [] } })
  await pane.input({ key: 'search', text: 'widget', kind: 'change' })
  const before = lists
  await foot.press({ key: 'issues' })
  await clock.advance(1)
  expect(lists).toBe(before + 1)
  expect(await pane.find({ type: 'Button', key: 'view-12' })).toBeUndefined()
})
