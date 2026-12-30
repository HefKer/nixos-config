export type Topic = 'config' | 'ricing' | 'modding' | 'gaming' | 'research'
export type Pick = { topic: Topic | null; by: 'guess' | 'person'; tries: number }

declare module 'claude-code' {
  interface PluginState {
    'session-look': { pick: Shaped<Pick> }
  }
}
