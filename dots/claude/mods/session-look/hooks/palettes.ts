import type { ThemeColors } from 'claude-code'

import { makeColors } from './make-colors.js'

type Definition = Parameters<typeof makeColors>[0]

const steps = (s0: string, s1: string, s2: string, s3: string, text: string, second: string, muted: string) => ({
  gray: {
    anchors: {
      'surface-0': s0,
      'surface-1': s1,
      'surface-2': s2,
      'surface-3': s3,
      'text-primary': text,
      'text-secondary': second,
      'text-muted': muted,
    },
  },
})

const definitions = {
  // Everforest "soft", as DankMaterialShell, WezTerm, btop and nvim draw it here.
  // Accent is the desktop's green; success is Everforest's aqua, so the two stay apart in code.
  everforest: {
    label: 'Everforest soft',
    dark: {
      gray: {
        anchors: {
          'surface-0': '#333c43',
          // Closer together than Everforest's own steps: Desktop ignores a theme whose menus sit too near the text.
          'surface-1': '#363f46',
          'surface-2': '#384248',
          'surface-3': '#3a444a',
          'text-primary': '#d3c6aa',
          'text-secondary': '#c4bda5',
          'text-muted': '#b0b5a3',
        },
      },
      roles: {
        // 300 colours text and links, 450 fills buttons (DMS's primaryContainer).
        accent: { seed: '#a7c080', stops: { 250: '#b5cb93', 300: '#a7c080', 400: '#86a05c', 450: '#6c8446', 500: '#60773d' } },
        danger: '#e67e80',
        success: '#83c092',
        // The default fill is too light behind the page's text, which stops Desktop painting the theme.
        warning: { seed: '#dbbc7f', fillShade: 400 },
        pro: { seed: '#d699b6', stops: { 250: '#dfadc5', 300: '#d699b6' } },
      },
      git: {
        added: '#a7c080',
        removed: '#e67e80',
        modified: '#7fbbb3',
        merged: '#d699b6',
        closed: '#e67e80',
        conflicting: '#e69875',
        draft: '#9da9a0',
      },
    },
    light: {
      gray: {
        anchors: {
          'surface-0': '#f3ead3',
          'surface-1': '#f8f0dc',
          'surface-2': '#fdf6e3',
          'text-primary': '#3f4b52',
          'text-secondary': '#4f5c63',
          'text-muted': '#5c6a72',
        },
      },
      roles: { accent: '#8da101', danger: '#f85552', success: '#35a77c', warning: '#dfa000', pro: '#df69ba' },
    },
  },
  'rose-pine': {
    label: 'Rosé Pine',
    dark: {
      ...steps('#191724', '#1f1d2e', '#232136', '#26233a', '#e0def4', '#c4c0dc', '#a09cb8'),
      roles: { accent: '#ebbcba', danger: '#eb6f92', success: '#9ccfd8', warning: '#f6c177', pro: '#c4a7e7' },
    },
    light: {
      ...steps('#faf4ed', '#fdf8f2', '#fffaf3', '#fffaf3', '#464261', '#575279', '#696482'),
      roles: { accent: '#d7827e', danger: '#b4637a', success: '#56949f', warning: '#ea9d34', pro: '#907aa9' },
    },
  },
  gruvbox: {
    label: 'Gruvbox',
    dark: {
      ...steps('#282828', '#2c2b2a', '#32302f', '#363332', '#ebdbb2', '#d5c4a1', '#bdae93'),
      roles: { accent: '#fe8019', danger: '#fb4934', success: '#b8bb26', warning: { seed: '#fabd2f', fillShade: 400 }, pro: '#d3869b' },
    },
    light: {
      ...steps('#f2e5bc', '#f7ecc2', '#fbf1c7', '#fbf1c7', '#3c3836', '#504945', '#665c54'),
      roles: { accent: '#af3a03', danger: '#9d0006', success: '#79740e', warning: '#b57614', pro: '#8f3f71' },
    },
  },
  'tokyo-night': {
    label: 'Tokyo Night',
    dark: {
      ...steps('#1a1b26', '#1f2335', '#24283b', '#292e42', '#c0caf5', '#a9b1d6', '#9aa5ce'),
      roles: { accent: '#7aa2f7', danger: '#f7768e', success: '#9ece6a', warning: '#e0af68', pro: '#bb9af7' },
    },
    light: {
      ...steps('#e1e2e7', '#e9e9ed', '#f0f0f3', '#f0f0f3', '#343b58', '#40486a', '#565a6e'),
      roles: { accent: '#2e7de9', danger: '#f52a65', success: '#587539', warning: '#8c6c3e', pro: '#9854f1' },
    },
  },
  nord: {
    label: 'Nord',
    dark: {
      ...steps('#2e3440', '#323845', '#353b49', '#3b4252', '#eceff4', '#d8dee9', '#b4bccb'),
      roles: { accent: '#88c0d0', danger: '#bf616a', success: '#a3be8c', warning: { seed: '#ebcb8b', fillShade: 400 }, pro: '#b48ead' },
    },
    light: {
      ...steps('#e5e9f0', '#eceff4', '#f3f5f8', '#f3f5f8', '#2e3440', '#434c5e', '#4c566a'),
      roles: { accent: '#5e81ac', danger: '#bf616a', success: '#6d8f57', warning: '#b58900', pro: '#8f6a88' },
    },
  },
} satisfies Record<string, Definition>

export type Palette = keyof typeof definitions

export const paint = (name: Palette): { theme: ThemeColors; problems: string[] } => makeColors(definitions[name])
