import { definePreset } from '@primeuix/themes';
import Aura from '@primeuix/themes/aura';
import { primitive } from '@primeuix/themes/aura/base';
import type { Preset } from '@primeuix/themes/types';
import { AppThemePreset } from './theme-presets.token';

/**
 * Aura stays eager: it is the fallback preset and its primitive palette backs the color swatches
 * shown before any other preset is resolved. Lara and Nora are loaded on demand, which keeps roughly
 * 300 KB out of the initial bundle for applications that never switch away from the default theme.
 */
export const standardThemePresets: ReadonlyArray<AppThemePreset> = [
  { id: 'Aura', label: 'Aura', preset: Aura as Preset },
  { id: 'Lara', label: 'Lara', preset: () => import('@primeuix/themes/lara').then((m) => m.default as Preset) },
  { id: 'Nora', label: 'Nora', preset: () => import('@primeuix/themes/nora').then((m) => m.default as Preset) }
];

export const defaultTheme: AppThemePreset[] = [
  {
    id: 'Oip',
    label: 'Oip',
    preset: definePreset(Aura, {
      components: {
        toolbar: {
          colorScheme: {
            light: {
              root: {
                borderRadius: '0.7rem'
              }
            },
            dark: {
              root: {
                borderRadius: '0.7rem'
              }
            }
          }
        }
      }
    }),
    primaryColors: {
      rose: primitive['red']
    },
    surfaceColors: {
      zinc: {
        0: '#ffffff',
        50: '#fafafa',
        100: '#f4f4f5',
        200: '#e4e4e7',
        300: '#d4d4d8',
        400: '#a1a1aa',
        500: '#71717a',
        600: '#52525b',
        700: '#3f3f46',
        800: '#27272a',
        900: '#18181b',
        950: '#09090b'
      }
    }
  },
  ...standardThemePresets
];
