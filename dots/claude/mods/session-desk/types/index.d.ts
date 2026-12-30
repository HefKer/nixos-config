export type Kind = 'do' | 'decide' | 'test'
/** `build` is on a rebuild: the commit it has to carry, and the system that ran when it was asked for. */
export type Step = { id: number; text: string; kind?: Kind; isDone: boolean; build?: { commit: string; system: string } }
export type Status = 'active' | 'waiting' | 'parked' | 'finished'
/** `filed` is the section the mod last put the session in, `declined` the one the person took it out of. */
export type Desk = { status: Status; note: string; filed: string | null; declined: string | null; isLeaving: boolean }
export type Keep = { until: number | null; pingedAt: number; span?: number; hold?: string }

declare module 'claude-code' {
  interface PluginState {
    'session-desk': { steps: Shaped<Step[]>; desk: Shaped<Desk>; keep: Shaped<Keep>; now: number; isPicking: boolean; isDoneShown: boolean }
  }
}
