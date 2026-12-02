import { Component, computed, effect, inject, input, output } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { SelectButtonModule } from 'primeng/selectbutton';
import { SitePalette } from '../../api/data-contracts';
import { provideTranslations } from '../../helpers/l10n.helper';
import { LayoutService } from '../../services/app.layout.service';
import { SitePaletteService } from '../../services/site-palette.service';
import en from './l10n/app-configurator.en.json';
import ru from './l10n/app-configurator.ru.json';

@Component({
  selector: 'app-configurator',
  imports: [FormsModule, ButtonModule, SelectButtonModule, TranslatePipe],
  template: `
    <div class="grid gap-6 md:grid-cols-2">
      <div class="flex flex-col gap-5">
        <fieldset>
          <legend class="mb-2 font-semibold">{{ 'app-configurator.presets' | translate }}</legend>
          <p-selectbutton
            id="oip-app-configurator-preset-select-button"
            optionLabel="label"
            optionValue="value"
            [allowEmpty]="false"
            [disabled]="disabled()"
            [options]="themes.presets"
            [ngModel]="selected().preset"
            [ngModelOptions]="{ standalone: true }"
            (ngModelChange)="change({ preset: $event })" />
        </fieldset>
        @for (group of colorGroups(); track group.key) {
          <fieldset>
            <legend class="mb-2 font-semibold">{{ group.label | translate }}</legend>
            <div class="flex flex-wrap gap-2">
              @for (color of group.colors; track color.name) {
                <button
                  type="button"
                  class="h-7 w-7 rounded-full border border-surface cursor-pointer"
                  [id]="'oip-app-configurator-' + group.key + '-color-' + color.name"
                  [class.ring-2]="selected()[group.key] === color.name"
                  [class.ring-offset-2]="selected()[group.key] === color.name"
                  [style.background-color]="color.name === 'noir' ? 'var(--p-text-color)' : color.palette[500]"
                  [attr.aria-label]="color.name"
                  [attr.aria-pressed]="selected()[group.key] === color.name"
                  [title]="color.name"
                  [disabled]="disabled()"
                  (click)="changeColor(group.key, color.name)"></button>
              }
            </div>
          </fieldset>
        }
      </div>
      <section
        id="oip-site-palette-preview"
        class="self-start rounded-border border border-surface bg-[var(--p-content-background)] p-4 text-color"
        [attr.style]="previewStyle()">
        <h2 class="!mb-2 text-base font-semibold">{{ 'app-configurator.preview' | translate }}</h2>
        <p class="mb-4 text-muted-color">{{ 'app-configurator.previewText' | translate }}</p>
        <p-button type="button" [label]="'app-configurator.previewButton' | translate" />
      </section>
    </div>
  `
})
export class AppConfiguratorComponent {
  private readonly translations = provideTranslations({ en, ru });
  private readonly layout = inject(LayoutService);
  protected readonly themes = inject(SitePaletteService);
  readonly palette = input<SitePalette | undefined>();
  readonly disabled = input(false);
  readonly paletteChange = output<SitePalette>();

  protected readonly selected = computed(() => this.themes.selection(this.palette() ?? {}));
  protected readonly colorGroups = computed(() => [
    {
      key: 'primary' as const,
      label: 'app-configurator.primary',
      colors: this.themes.primaryColors(this.selected().preset)
    },
    {
      key: 'surface' as const,
      label: 'app-configurator.surface',
      colors: this.themes.surfaceColors(this.selected().preset)
    }
  ]);
  protected readonly previewStyle = computed(() =>
    this.themes.previewStyle(this.selected(), this.layout.isDarkTheme() === true)
  );

  constructor() {
    effect(() => {
      void this.themes.loadPreview(this.selected().preset);
    });
  }

  protected changeColor(key: 'primary' | 'surface', name: string): void {
    this.change({ [key]: name });
  }

  protected change(changes: SitePalette): void {
    this.paletteChange.emit(this.themes.selection({ ...this.selected(), ...changes }));
  }
}
