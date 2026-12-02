import { isPlatformBrowser } from '@angular/common';
import { inject, Injectable, PLATFORM_ID, signal } from '@angular/core';
import { $t, toVariables } from '@primeuix/themes';
import type { PaletteDesignToken, Preset } from '@primeuix/themes/types';
import Aura from '@primeuix/themes/aura';
import { SitePalette } from '../api/data-contracts';
import { CustomizationApi } from '../api/customization.api';
import { LayoutService } from './app.layout.service';
import { standardThemePresets } from './app-default.theme';
import {
  APP_THEME_PRESETS,
  APP_THEME_PRESETS_MERGE_MODE,
  AppThemePreset,
  AppThemePresetLoader
} from './theme-presets.token';

function isPresetLoader(preset: AppThemePreset['preset']): preset is AppThemePresetLoader {
  return typeof preset === 'function';
}

const PRIMARY_COLORS = [
  'emerald',
  'green',
  'lime',
  'orange',
  'amber',
  'yellow',
  'teal',
  'cyan',
  'sky',
  'blue',
  'indigo',
  'violet',
  'purple',
  'fuchsia',
  'pink',
  'rose'
] as const;

type ThemeColor = {
  name: string;
  palette: PaletteDesignToken;
};

export interface SelectedPalette {
  preset: string;
  primary: string | null;
  surface: string | null;
}

@Injectable({ providedIn: 'root' })
export class SitePaletteService {
  private readonly api = inject(CustomizationApi);
  private readonly layout = inject(LayoutService);
  private readonly platformId = inject(PLATFORM_ID);
  private readonly injectedThemePresets = inject(APP_THEME_PRESETS);
  private readonly themePresetMergeMode = inject(APP_THEME_PRESETS_MERGE_MODE);

  private readonly themePresets = this.getThemePresets();

  private readonly themePresetsMap = new Map(this.themePresets.map((theme) => [theme.id, theme]));

  private readonly defaultThemePreset = this.themePresets[0] ?? standardThemePresets[0];

  /**
   * Presets resolved so far, keyed by theme id. Seeded with the eagerly provided ones and filled in
   * as loaders resolve; it is a signal so the color swatches recompute once a preset arrives.
   */
  private readonly resolvedPresets = signal<ReadonlyMap<string, Preset>>(
    new Map(
      this.themePresets
        .filter((theme) => !isPresetLoader(theme.preset))
        .map((theme) => [theme.id, theme.preset as Preset])
    )
  );

  private readonly pendingPresets = new Map<string, Promise<Preset>>();

  private readonly fallbackPrimaryColors = ((
    standardThemePresets[0].preset as { primitive?: Record<string, PaletteDesignToken> }
  ).primitive ?? {}) as Record<string, PaletteDesignToken>;

  readonly presets = this.themePresets.map((theme) => ({ label: theme.label ?? theme.id, value: theme.id }));

  private readonly surfaces: ThemeColor[] = [
    {
      name: 'slate',
      palette: {
        0: '#ffffff',
        50: '#f8fafc',
        100: '#f1f5f9',
        200: '#e2e8f0',
        300: '#cbd5e1',
        400: '#94a3b8',
        500: '#64748b',
        600: '#475569',
        700: '#334155',
        800: '#1e293b',
        900: '#0f172a',
        950: '#020617'
      }
    },
    {
      name: 'gray',
      palette: {
        0: '#ffffff',
        50: '#f9fafb',
        100: '#f3f4f6',
        200: '#e5e7eb',
        300: '#d1d5db',
        400: '#9ca3af',
        500: '#6b7280',
        600: '#4b5563',
        700: '#374151',
        800: '#1f2937',
        900: '#111827',
        950: '#030712'
      }
    },
    {
      name: 'zinc',
      palette: {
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
    },
    {
      name: 'neutral',
      palette: {
        0: '#ffffff',
        50: '#fafafa',
        100: '#f5f5f5',
        200: '#e5e5e5',
        300: '#d4d4d4',
        400: '#a3a3a3',
        500: '#737373',
        600: '#525252',
        700: '#404040',
        800: '#262626',
        900: '#171717',
        950: '#0a0a0a'
      }
    },
    {
      name: 'stone',
      palette: {
        0: '#ffffff',
        50: '#fafaf9',
        100: '#f5f5f4',
        200: '#e7e5e4',
        300: '#d6d3d1',
        400: '#a8a29e',
        500: '#78716c',
        600: '#57534e',
        700: '#44403c',
        800: '#292524',
        900: '#1c1917',
        950: '#0c0a09'
      }
    },
    {
      name: 'soho',
      palette: {
        0: '#ffffff',
        50: '#ececec',
        100: '#dedfdf',
        200: '#c4c4c6',
        300: '#adaeb0',
        400: '#97979b',
        500: '#7f8084',
        600: '#6a6b70',
        700: '#55565b',
        800: '#3f4046',
        900: '#2c2c34',
        950: '#16161d'
      }
    },
    {
      name: 'viva',
      palette: {
        0: '#ffffff',
        50: '#f3f3f3',
        100: '#e7e7e8',
        200: '#cfd0d0',
        300: '#b7b8b9',
        400: '#9fa1a1',
        500: '#87898a',
        600: '#6e7173',
        700: '#565a5b',
        800: '#3e4244',
        900: '#262b2c',
        950: '#0e1315'
      }
    },
    {
      name: 'ocean',
      palette: {
        0: '#ffffff',
        50: '#fbfcfc',
        100: '#F7F9F8',
        200: '#EFF3F2',
        300: '#DADEDD',
        400: '#B1B7B6',
        500: '#828787',
        600: '#5F7274',
        700: '#415B61',
        800: '#29444E',
        900: '#183240',
        950: '#0c1920'
      }
    }
  ];

  async initialize(): Promise<void> {
    if (!isPlatformBrowser(this.platformId)) return;

    let palette: SitePalette = {};
    try {
      palette = await this.api.getSitePalette();
    } catch (error) {
      console.warn('Could not load the site palette. Using the application default.', error);
    }
    const selected = this.selection(palette);
    const theme = this.getThemeById(selected.preset);
    const preset = await this.loadPreset(theme);
    this.buildTheme(preset, selected).use({ useDefaultOptions: true });
    this.layout.layoutConfig.update((config) => ({ ...config, ...selected, primary: selected.primary ?? undefined }));
  }

  selection(palette: SitePalette): SelectedPalette {
    const theme = this.getThemeById(palette.preset);
    const colors = this.getPrimaryColorOptions(theme);
    const surfaces = this.getSurfaceColorOptions(theme);
    const primary = colors.find((c) => c.name === (palette.primary ?? 'emerald')) ?? colors[0];
    const surface = surfaces.find((c) => c.name === palette.surface) ?? (theme.surfaceColors ? surfaces[0] : null);
    return { preset: theme.id, primary: primary?.name ?? null, surface: surface?.name ?? null };
  }

  primaryColors(preset: string) {
    return this.getPrimaryColorOptions(this.getThemeById(preset));
  }

  surfaceColors(preset: string) {
    return this.getSurfaceColorOptions(this.getThemeById(preset));
  }

  async loadPreview(preset: string): Promise<void> {
    await this.loadPreset(this.getThemeById(preset));
  }

  previewStyle(selected: SelectedPalette, dark: boolean): string {
    const preset = this.getResolvedPreset(this.getThemeById(selected.preset)) ?? Aura;
    const preview = this.buildTheme(preset, selected).define().preset;
    const mode = dark ? 'dark' : 'light';
    const { colorScheme, ...semantic } = preview.semantic;
    const { colorScheme: buttonScheme, ...button } = preview.components?.button ?? {};
    // Scope the draft tokens to the sample. References resolve against the same sample element.
    return [preview.primitive, semantic, colorScheme?.[mode], { button }, { button: buttonScheme?.[mode] }]
      .map((tokens) => toVariables(tokens ?? {}, { prefix: 'p' }).declarations)
      .join('');
  }

  private buildTheme(preset: Preset, selected: SelectedPalette) {
    const color = this.primaryColors(selected.preset).find((c) => c.name === selected.primary);
    const surface = this.surfaceColors(selected.preset).find((c) => c.name === selected.surface);
    return $t().preset(preset).preset(this.getPresetExt(selected.preset, color)).surfacePalette(surface?.palette);
  }

  private getPresetExt(preset: string, color?: ThemeColor) {
    if (color?.name === 'noir') {
      return {
        semantic: {
          primary: {
            50: '{surface.50}',
            100: '{surface.100}',
            200: '{surface.200}',
            300: '{surface.300}',
            400: '{surface.400}',
            500: '{surface.500}',
            600: '{surface.600}',
            700: '{surface.700}',
            800: '{surface.800}',
            900: '{surface.900}',
            950: '{surface.950}'
          },
          colorScheme: {
            light: {
              primary: {
                color: '{primary.950}',
                contrastColor: '#ffffff',
                hoverColor: '{primary.800}',
                activeColor: '{primary.700}'
              },
              highlight: {
                background: '{primary.950}',
                focusBackground: '{primary.700}',
                color: '#ffffff',
                focusColor: '#ffffff'
              }
            },
            dark: {
              primary: {
                color: '{primary.50}',
                contrastColor: '{primary.950}',
                hoverColor: '{primary.200}',
                activeColor: '{primary.300}'
              },
              highlight: {
                background: '{primary.50}',
                focusBackground: '{primary.300}',
                color: '{primary.950}',
                focusColor: '{primary.950}'
              }
            }
          }
        }
      };
    } else if (preset === 'Nora') {
      return {
        semantic: {
          primary: color?.palette,
          colorScheme: {
            light: {
              primary: {
                color: '{primary.600}',
                contrastColor: '#ffffff',
                hoverColor: '{primary.700}',
                activeColor: '{primary.800}'
              },
              highlight: {
                background: '{primary.600}',
                focusBackground: '{primary.700}',
                color: '#ffffff',
                focusColor: '#ffffff'
              }
            },
            dark: {
              primary: {
                color: '{primary.500}',
                contrastColor: '{surface.900}',
                hoverColor: '{primary.400}',
                activeColor: '{primary.300}'
              },
              highlight: {
                background: '{primary.500}',
                focusBackground: '{primary.400}',
                color: '{surface.900}',
                focusColor: '{surface.900}'
              }
            }
          }
        }
      };
    } else {
      return {
        semantic: {
          primary: color?.palette,
          colorScheme: {
            light: {
              primary: {
                color: '{primary.500}',
                contrastColor: '#ffffff',
                hoverColor: '{primary.600}',
                activeColor: '{primary.700}'
              },
              highlight: {
                background: '{primary.50}',
                focusBackground: '{primary.100}',
                color: '{primary.700}',
                focusColor: '{primary.800}'
              }
            },
            dark: {
              primary: {
                color: '{primary.400}',
                contrastColor: '{surface.900}',
                hoverColor: '{primary.300}',
                activeColor: '{primary.200}'
              },
              highlight: {
                background: 'color-mix(in srgb, {primary.400}, transparent 84%)',
                focusBackground: 'color-mix(in srgb, {primary.400}, transparent 76%)',
                color: 'rgba(255,255,255,.87)',
                focusColor: 'rgba(255,255,255,.87)'
              }
            }
          }
        }
      };
    }
  }

  private getThemePresets(): AppThemePreset[] {
    const source = this.themePresetMergeMode === 'replaceDefaults' ? [] : [...standardThemePresets];
    const result = [...source];
    for (const theme of this.injectedThemePresets ?? []) {
      if (!theme?.id || !theme?.preset) {
        continue;
      }
      const index = result.findIndex((item) => item.id === theme.id);
      if (index >= 0) {
        result[index] = theme;
      } else {
        result.push(theme);
      }
    }
    return result;
  }

  private getThemeById(themeId?: string | null): AppThemePreset {
    return this.themePresetsMap.get(themeId ?? '') ?? this.defaultThemePreset;
  }

  /**
   * The preset of a theme, or `undefined` while its loader is still in flight.
   */
  private getResolvedPreset(theme: AppThemePreset): Preset | undefined {
    return isPresetLoader(theme.preset) ? this.resolvedPresets().get(theme.id) : theme.preset;
  }

  /**
   * Resolves a theme preset, running its loader at most once and caching the result.
   * A failed load falls back to the default preset so the configurator stays usable.
   */
  private async loadPreset(theme: AppThemePreset): Promise<Preset> {
    const resolved = this.getResolvedPreset(theme);
    if (resolved) {
      return resolved;
    }

    const pending = this.pendingPresets.get(theme.id);
    if (pending) {
      return pending;
    }

    const load = (theme.preset as AppThemePresetLoader)()
      .then((preset) => {
        this.resolvedPresets.update((presets) => new Map(presets).set(theme.id, preset));
        return preset;
      })
      .catch((error) => {
        console.error(`[AppConfigurator] Failed to load theme preset "${theme.id}".`, error);
        return this.getResolvedPreset(this.defaultThemePreset) ?? (Aura as Preset);
      })
      .finally(() => this.pendingPresets.delete(theme.id));

    this.pendingPresets.set(theme.id, load);
    return load;
  }

  private getPrimaryColorOptions(activeThemePreset: AppThemePreset): ThemeColor[] {
    if (activeThemePreset.primaryColors) {
      return Object.entries(activeThemePreset.primaryColors)
        .filter((entry): entry is [string, PaletteDesignToken] => Boolean(entry[1]))
        .map(([name, palette]) => ({ name, palette }));
    }

    const presetPalette =
      (this.getResolvedPreset(activeThemePreset) as { primitive?: Record<string, PaletteDesignToken> } | undefined)
        ?.primitive ?? {};
    const palettes: ThemeColor[] = [{ name: 'noir', palette: {} }];

    PRIMARY_COLORS.forEach((color) => {
      palettes.push({
        name: color,
        palette: presetPalette[color] ?? this.fallbackPrimaryColors[color]
      });
    });

    return palettes;
  }

  private getSurfaceColorOptions(activeThemePreset: AppThemePreset): ThemeColor[] {
    if (activeThemePreset.surfaceColors) {
      return Object.entries(activeThemePreset.surfaceColors)
        .filter((entry): entry is [string, PaletteDesignToken] => Boolean(entry[1]))
        .map(([name, palette]) => ({ name, palette }));
    }

    return this.surfaces;
  }
}
