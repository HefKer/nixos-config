import { describe, expect, mock, test } from 'claude-code/testing'

import { paint } from './palettes'
import { TOPICS, topicOf } from './register'

describe('palettes', () => {
  for (const { palette } of Object.values(TOPICS)) {
    test(`Desktop paints ${palette}`, () => {
      expect(paint(palette).problems.filter(line => line.startsWith("Desktop won't paint"))).toEqual([])
    })
  }
})

test('an answer names its topic, anything else none', () => {
  expect(topicOf(' Gaming.\n')).toBe('gaming')
  expect(topicOf('unclear')).toBe(null)
  expect(topicOf('')).toBe(null)
})

const USAGE = { input_tokens: 0, output_tokens: 0, cache_read_input_tokens: 0, cache_creation_input_tokens: 0 }
const TYPED = { origin: { kind: 'composer' }, presentation: { isFullscreen: false, columns: 80 } } as const

test('/look picks a theme by topic or palette, and lists them', async ($, on) => {
  const labels: string[] = []
  on('command.register', () => ({ value: { command: 'look' } }))
  on('session.start', (_, e) => ({ cwd: e.cwd }))
  on('theme.set', (_, e) => {
    labels.push(e.colors?.label ?? '')

    return { value: { isDrawn: true, requestId: 'theme' } }
  })
  await $.session.start({ cwd: '/', surface: 'desktop', isInteractive: true })
  const run = (args: string) => $.command.run({ command: 'look', args, ...TYPED })
  await run('gaming')
  await run('gruvbox')
  await run('auto')
  expect(labels).toEqual(['Everforest soft', 'Tokyo Night', 'Gruvbox', 'Everforest soft'])
  expect((await run('')).text).toMatch(/config \(default\)/)
  expect(labels.length).toBe(4)
})

test('the first message picks the theme, a vague one leaves it', async ($, on) => {
  const labels: string[] = []
  const answers = ['unclear', 'modding', 'gaming']
  const clock = mock.clock(on)
  let asked = 0
  on('theme.set', (_, e) => {
    labels.push(e.colors?.label ?? '')

    return { value: { isDrawn: true, requestId: 'theme' } }
  })
  on('session.surfaces', () => ({ value: ['desktop'] }))
  on('model.complete', () => ({ value: { isAnswered: true, text: answers[asked++] ?? '', model: 'haiku', usage: USAGE } }))
  on('prompt.submit', (_, e) => ({ text: e.text }))
  const say = async (text: string) => {
    await $.prompt.submit({ text, origin: TYPED.origin, wait: false })
    await clock.advance(1)
  }
  await say('hey')
  await say('our mod breaks')
  await say('what should I play')
  expect(labels).toEqual(['Everforest soft', 'Gruvbox'])
  expect(asked).toBe(2)
})
