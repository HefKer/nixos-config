import type { Register, ThemeSetArgs } from 'claude-code'

import { makeColors } from './make-colors.js'

// Everforest "soft", as DankMaterialShell, WezTerm, btop and nvim draw it here.
// Accent is the desktop's green; success is Everforest's aqua, so the two stay apart in code.
const { theme, problems } = makeColors({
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
})

const LOOK: ThemeSetArgs = { colors: theme }

export const register: Register = on => {
  on('session.start', async ($, e, next) => {
    const unpainted = problems.find(line => line.startsWith("Desktop won't paint"))

    if (unpainted !== undefined) {
      $.ui.toast(unpainted)
    }
    await $.theme.set(LOOK)

    return next(e)
  })
}
