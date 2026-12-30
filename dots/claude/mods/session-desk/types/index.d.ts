export type Step = { id: number; text: string; isDone: boolean }
export type Keep = { until: number | null; pingedAt: number; hold?: string }

declare module 'claude-code' {
  interface PluginState {
    'session-desk': { steps: Shaped<Step[]>; keep: Shaped<Keep>; now: number; isPicking: boolean; isDoneShown: boolean }
  }
}
