import type { EngineInterface } from 'claude-code'

import type { Desk, Step } from '../types'

// The app's own tools, which its sidebar and menus use too.
async function ask($: EngineInterface, server: string, tool: string, args: Record<string, unknown> = {}): Promise<{ isError: boolean; text: string }> {
  const { content, isError } = await $.mcp.call(server, tool, args)

  return { isError, text: content.map(part => ('text' in part ? String(part.text) : '')).join('\n') }
}

type Self = { group?: { name: string } | null; pinned?: boolean }

async function readSelf($: EngineInterface): Promise<Self> {
  const { isError, text } = await ask($, 'ccd_session_mgmt', 'get_session', { session_id: 'self' })

  return isError ? {} : (JSON.parse(text) as Self)
}

/**
 * Puts the session in `section`, null for none, and answers what to remember.
 * One the person filed, took out or pinned stays where it is.
 */
export async function fileSession($: EngineInterface, desk: Desk, section: string | null): Promise<Pick<Desk, 'filed' | 'declined'>> {
  const same = { filed: desk.filed, declined: desk.declined }
  const { group, pinned } = await readSelf($)

  if (group === undefined || pinned === true) {
    return same
  }
  const current = group?.name ?? null

  if (current !== desk.filed) {
    if (current !== null) {
      return same
    }
    // Taken out by hand: left out until it belongs somewhere else.
    same.filed = null
    same.declined = desk.filed
  }

  if (section === current || (section !== null && section === same.declined)) {
    return same
  }
  const sections = JSON.parse((await ask($, 'ccd_sidebar', 'list_sections')).text) as { id: string; name: string }[]
  const id = section === null ? 'sessions' : sections.find(one => one.name === section)?.id

  if (id === undefined) {
    return same
  }
  const moved = await ask($, 'ccd_sidebar', 'move_sessions', { session_ids: ['self'], section_id: id })

  if (moved.isError) {
    $.ui.log(`not filed: ${moved.text}`)

    return same
  }
  $.ui.toast(section === null ? `Taken out of ${current}` : `Filed under ${section}`)

  return { filed: section, declined: null }
}

export async function isPinned($: EngineInterface): Promise<boolean> {
  return (await readSelf($)).pinned === true
}

/** The app refuses while the session is on screen, so this is tried again until the person has left it. */
export async function archiveSession($: EngineInterface): Promise<void> {
  const { isError, text } = await ask($, 'ccd_session_mgmt', 'archive_session', { session_id: 'self', reason: 'Archive pressed in the steps panel' })

  if (isError) {
    $.ui.log(`not archived yet: ${text}`)
  }
}

/** What a rebuild has to carry, read when it is asked for; undefined away from the NixOS repo. */
export async function readBuild($: EngineInterface): Promise<Step['build']> {
  const { stdout } = await $.process.run(['sh', '-c', 'readlink /run/current-system && git -C ~/nixos rev-parse HEAD'])
  const [system, commit] = stdout.trim().split('\n')

  return system !== undefined && commit !== undefined ? { system, commit } : undefined
}

/** Whether another system runs than when the rebuild was asked for, and it was built from that commit or later. */
export async function isBuilt($: EngineInterface, build: NonNullable<Step['build']>): Promise<boolean> {
  const script = '[ "$(readlink /run/current-system)" != "$1" ] && rev=$(nixos-version --configuration-revision) && git -C ~/nixos merge-base --is-ancestor "$2" "${rev%-dirty}"'

  return (await $.process.run(['sh', '-c', script, 'sh', build.system, build.commit])).exitCode === 0
}
