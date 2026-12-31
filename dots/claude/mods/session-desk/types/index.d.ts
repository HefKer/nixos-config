export type Kind = 'do' | 'decide' | 'test'
/** `build` is on a rebuild: the commit it has to carry, and the system that ran when it was asked for. */
export type Step = { id: number; text: string; kind?: Kind; isDone: boolean; build?: { commit: string; system: string } }
export type Status = 'active' | 'waiting' | 'parked' | 'finished'
/** `filed` is the section the mod last put the session in, `declined` the one the person took it out of. */
export type Desk = { status: Status; note: string; filed: string | null; declined: string | null; isLeaving: boolean }
export type Keep = { until: number | null; pingedAt: number; span?: number; hold?: string }
export type Issue = { number: number; title: string; labels: string[]; url: string }
/** `typed` is what the search box starts from: fed `query` back, it could lose letters typed since. `open` is the one being read, its `text` null while it loads. */
export type IssueView = {
  repo: string | null
  list: Issue[]
  isLoading: boolean
  error: string | null
  query: string
  typed: string
  label: string
  shown: number
  open: (Issue & { text: string | null }) | null
}
/** What a session tells the others about its `Keep`, in the mod's store. */
export type SharedKeep = { until: number | null; pingedAt: number }
/** `app` is the desktop app's id for it, null for one in a terminal. */
export type WarmSession = { id: string; app: string | null; title: string; ends: number; until: number | null; tokens: number }
export type WarmView = { list: WarmSession[]; isLoading: boolean; error: string | null; isColdShown: boolean }

declare module 'claude-code' {
  interface PluginState {
    'session-desk': { steps: Shaped<Step[]>; desk: Shaped<Desk>; keep: Shaped<Keep>; now: number; isPicking: boolean; isDoneShown: boolean; issues: IssueView; warm: WarmView; savedEnd: number | null }
  }
}
