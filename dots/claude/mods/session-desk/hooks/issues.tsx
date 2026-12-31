import { atom, read, update } from 'claude-code'
import type { EngineInterface, On } from 'claude-code'

import type { Issue, IssueView } from '../types'

const PANE = 'session-issues'
const PAGE = 30
const EMPTY: IssueView = { repo: null, list: [], isLoading: false, error: null, query: '', typed: '', label: 'all', shown: PAGE, open: null }

const view = atom({ plugin: 'session-desk', key: 'issues' } as const, EMPTY)

/** The tracker of the `backlog` project whose name is a directory on the path, as Neovim's issue list picks it. */
export const trackerFor = (cwd: string, projects: string): string | null => {
  let name: string | undefined

  for (const line of projects.split('\n')) {
    name = /^\s*-\s*name:\s*(\S+)/.exec(line)?.[1] ?? name
    const repo = /^\s*repo:\s*(\S+)/.exec(line)?.[1]

    if (repo !== undefined && name !== undefined && `${cwd}/`.includes(`/${name}/`)) {
      return repo
    }
  }

  return null
}

/** Issues with the label that hold every word typed, in the number, title or labels. */
export const search = (list: readonly Issue[], query: string, label: string): Issue[] => {
  const words = query.toLowerCase().split(/\s+/).filter(word => word !== '')

  return list.filter(issue => {
    const text = `#${issue.number} ${issue.title} ${issue.labels.join(' ')}`.toLowerCase()

    return (label === 'all' || issue.labels.includes(label)) && words.every(word => text.includes(word))
  })
}

async function run($: EngineInterface, argv: readonly string[]): Promise<string> {
  const { exitCode, stdout, stderr } = await $.process.run(argv)

  if (exitCode !== 0) {
    throw new Error(stderr.trim().split('\n').at(-1) ?? `${argv[0]} failed`)
  }

  return stdout
}

function change($: EngineInterface, to: Partial<IssueView>) {
  return update($, view, v => ({ ...v, ...to }))
}

async function load($: EngineInterface) {
  await change($, { isLoading: true, error: null })

  try {
    const [cwd = '', ...projects] = (await run($, ['sh', '-c', 'pwd; cat ~/.config/backlog/projects.yaml 2>/dev/null || true'])).split('\n')
    const repo = trackerFor(cwd, projects.join('\n')) ?? (await run($, ['gh', 'repo', 'view', '--json', 'nameWithOwner', '--jq', '.nameWithOwner'])).trim()
    const found = await run($, ['gh', 'issue', 'list', '--repo', repo, '--limit', '1000', '--json', 'number,title,labels,url', '--jq', 'map(.labels |= map(.name))'])
    await change($, { repo, list: JSON.parse(found) as Issue[], isLoading: false })
  } catch (error) {
    await change($, { isLoading: false, error: error instanceof Error ? error.message : String(error) })
  }
}

const show = async ($: EngineInterface, number: number) => {
  await change($, { open: { number, title: '', url: '', labels: [], text: null } })

  try {
    const { repo } = await read($, view)
    const found = JSON.parse(await run($, ['gh', 'issue', 'view', String(number), '--repo', String(repo), '--json', 'title,url,labels,body,comments'])) as {
      title: string
      url: string
      labels: { name: string }[]
      body: string
      comments: { author: { login: string }; createdAt: string; body: string }[]
    }
    const comments = found.comments.slice(-10).map(one => `---\n\n**${one.author.login}**, ${one.createdAt.slice(0, 10)}\n\n${one.body.slice(0, 5000)}`)
    const text = [found.body.slice(0, 30_000) || '*No description*', ...comments].join('\n\n').replace(/\r/g, '')
    // Another one may have been picked while this one loaded.
    await update($, view, v => (v.open?.number === number ? { ...v, open: { number, title: found.title, url: found.url, labels: found.labels.map(one => one.name), text } } : v))
  } catch (error) {
    await change($, { open: null, error: error instanceof Error ? error.message : String(error) })
  }
}

const askClaude = async ($: EngineInterface, issue: Pick<Issue, 'number' | 'title'>) => {
  const { repo } = await read($, view)
  const { isFilled } = await $.prompt.fill({ text: `Read ${repo}#${issue.number} (${issue.title}) and `, mode: 'append' })

  if (!isFilled) {
    $.ui.toast('The message box is not free right now')
  }
}

/** Opens the panel as it was left, its list fetched again. */
export async function openIssues($: EngineInterface): Promise<void> {
  await $.ui.open({ id: PANE, title: 'Issues' })
  $.clock.after(0, () => load($))
}

export function registerIssues(on: On): void {
  on('command.run', { command: 'issues' }, async ($, e) => {
    const asked = e.args.trim()
    const number = /^#?(\d+)$/.exec(asked)?.[1]
    const query = number === undefined ? asked : ''
    await change($, { query, typed: query, label: 'all', shown: PAGE, open: null })
    await $.ui.open({ id: PANE, title: 'Issues' })
    // The last list stays up while a new one is fetched.
    $.clock.after(0, async () => {
      await load($)

      if (number !== undefined) {
        await show($, Number(number))
      }
    })

    return { text: 'Issues panel opened.' }
  })

  on('ui.render', { component: 'Pane', requestId: PANE }, async ($, e) => {
    const { Box, Button, Input, Link, Markdown, Select, Text } = $.ui.resolve(e)
    const { repo, list, isLoading, error, query, typed, label, shown, open } = await read($, view)

    if (open !== null) {
      return (
        <Box flexDirection="column" gap="lg">
          <Box gap="sm" alignItems="center">
            <Button key="back" label="Back" onPress={() => change($, { open: null, typed: query })} />
            {open.text !== null && <Button key="ask" label="Ask Claude" onPress={() => askClaude($, open)} />}
            {open.text !== null && <Link href={open.url}>Open on GitHub</Link>}
          </Box>
          <Box flexDirection="column">
            <Text bold>{`#${open.number} ${open.title}`}</Text>
            {open.labels.length > 0 && <Text dimColor>{open.labels.join(', ')}</Text>}
          </Box>
          {open.text === null ? <Text dimColor>Loading…</Text> : <Markdown text={open.text} />}
        </Box>
      )
    }
    const found = search(list, query, label)
    const labels = [...new Set(list.flatMap(issue => issue.labels))].sort()
    const count = isLoading && list.length === 0 ? 'Loading…' : `${found.length} open${repo === null ? '' : ` in ${repo}`}${isLoading ? ', refreshing…' : ''}`

    return (
      <Box flexDirection="column" gap="lg">
        <Box flexDirection="column" gap="sm">
          <Input
            key="search"
            placeholder="Search number, title or label"
            submitLabel="view first"
            value={typed}
            onInput={value => change($, { query: value, shown: PAGE })}
            onSubmit={async value => {
              const [first] = search(list, value, label)

              if (first !== undefined) {
                await show($, first.number)
              }
            }}
          />
          <Box justifyContent="space-between" alignItems="center" gap="sm">
            <Text dimColor>{count}</Text>
            {labels.length > 0 && (
              <Select
                key="label"
                label="Label"
                value={label}
                options={[{ value: 'all', label: 'All' }, ...labels.map(value => ({ value }))]}
                onSelect={value => change($, { label: value, shown: PAGE })}
              />
            )}
          </Box>
          {error !== null && <Text color="error">{error}</Text>}
        </Box>
        <Box flexDirection="column" gap="sm">
          {found.slice(0, shown).map(issue => (
            <Box justifyContent="space-between" alignItems="center" gap="sm">
              <Box flexDirection="column" flexShrink={1}>
                <Text>{`#${issue.number} ${issue.title}`}</Text>
                {issue.labels.length > 0 && <Text dimColor>{issue.labels.join(', ')}</Text>}
              </Box>
              <Box gap="sm">
                <Button key={`view-${issue.number}`} label="View" onPress={() => show($, issue.number)} />
                <Button key={`ask-${issue.number}`} label="Ask" dimColor onPress={() => askClaude($, issue)} />
              </Box>
            </Box>
          ))}
          {found.length > shown && <Button key="more" label={`Show ${Math.min(PAGE, found.length - shown)} more`} onPress={() => change($, { shown: shown + PAGE })} />}
        </Box>
      </Box>
    )
  })
}
