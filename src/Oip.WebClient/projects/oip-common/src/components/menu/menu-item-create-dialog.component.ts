import { Component, EventEmitter, inject, Input, OnInit, Output } from '@angular/core';
import { ButtonModule } from 'primeng/button';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { PrimeIcons } from 'primeng/api';
import { FormsModule } from '@angular/forms';
import { TranslatePipe } from '@ngx-translate/core';
import { AddModuleInstanceDto, ModuleKeyValueDto } from '../../api/data-contracts';
import { MenuApi } from '../../api/menu.api';
import { MenuService } from '../../services/app.menu.service';
import { MsgService } from '../../services/msg.service';

type PrimeIconOption = {
  label: string;
  value: string;
};

@Component({
  selector: 'menu-item-create-dialog',
  standalone: true,
  imports: [ButtonModule, DialogModule, InputTextModule, SelectModule, FormsModule, TranslatePipe],
  template: `
    <p-dialog
      header="{{ 'menuItemCreateDialogComponent.header' | translate }}"
      [modal]="true"
      [style]="{ width: '40rem' }"
      [(visible)]="visible"
      (keydown.enter)="save()">
      @if (menuService.contextMenuItem) {
        <div class="flex items-center gap-4 mb-4 mt-1">
          <label class="font-semibold w-1/3" for="oip-menu-item-create-dialog-parent-input">
            {{ 'menuItemCreateDialogComponent.parentLabel' | translate }}
          </label>
          <input
            autocomplete="off"
            class="flex-auto"
            disabled
            id="oip-menu-item-create-dialog-parent-input"
            pInputText
            [ngModel]="menuService.contextMenuItem?.label" />
        </div>
      }
      <div class="flex items-center gap-4 mb-4">
        <label class="font-semibold w-1/3" for="oip-menu-item-create-label">
          {{ 'menuItemCreateDialogComponent.label' | translate }}
        </label>
        <input autocomplete="off" class="flex-auto" id="oip-menu-item-create-label" pInputText [(ngModel)]="label" />
      </div>
      <div class="flex items-center gap-4 mb-4">
        <label class="font-semibold w-1/3" for="oip-menu-item-create-module">
          {{ 'menuItemCreateDialogComponent.module' | translate }}
        </label>
        <p-select
          appendTo="body"
          class="flex-auto"
          filterBy="value"
          filterPlaceholder="{{ 'menuItemCreateDialogComponent.searchModule' | translate }}"
          id="oip-menu-item-create-module"
          optionLabel="value"
          optionValue="key"
          placeholder="{{ 'menuItemCreateDialogComponent.selectModule' | translate }}"
          scrollHeight="18rem"
          [filter]="true"
          [options]="moduleOptions"
          [(ngModel)]="selectModule"
          (ngModelChange)="onModuleChange($event)" />
      </div>
      @if (isLink) {
        <div class="flex items-center gap-4 mb-4">
          <label class="font-semibold w-1/3" for="oip-menu-item-create-url">URL</label>
          <input class="flex-auto" id="oip-menu-item-create-url" maxlength="1024" pInputText
            placeholder="https://example.com" type="url" [(ngModel)]="url" />
        </div>
      }
      <div class="flex items-center gap-4 mb-4">
        <label class="font-semibold w-1/3" for="oip-menu-item-create-dialog-icon">
          {{ 'menuItemCreateDialogComponent.icon' | translate }}
        </label>
        <p-select
          appendTo="body"
          class="flex-auto"
          filterBy="label,value"
          id="oip-menu-item-create-dialog-icon"
          optionLabel="label"
          optionValue="value"
          scrollHeight="18rem"
          [filter]="true"
          [options]="iconOptions"
          [(ngModel)]="selectIcon">
          <ng-template let-icon pTemplate="selectedItem">
            <div class="flex items-center gap-2">
              <i [class]="icon.value"></i>
              <span>{{ icon.label }}</span>
            </div>
          </ng-template>
          <ng-template let-icon pTemplate="item">
            <div class="flex items-center gap-2">
              <i [class]="icon.value"></i>
              <span>{{ icon.label }}</span>
            </div>
          </ng-template>
        </p-select>
      </div>
      <div class="flex justify-end gap-2">
        <p-button
          id="oip-menu-item-create-cancel"
          label="{{ 'menuItemCreateDialogComponent.cancel' | translate }}"
          severity="secondary"
          [disabled]="saving"
          (click)="changeVisible()" />
        <p-button
          id="oip-menu-item-create-save"
          label="{{ 'menuItemCreateDialogComponent.save' | translate }}"
          [disabled]="!canSave"
          [loading]="saving"
          (click)="save()" />
      </div>
    </p-dialog>
  `
})
export class MenuItemCreateDialogComponent implements OnInit {
  private static readonly defaultIcon = 'pi pi-box';
  protected readonly menuService = inject(MenuService);
  protected readonly menu = inject(MenuApi);
  private readonly msgService = inject(MsgService);
  @Input() visible!: boolean;
  @Output() visibleChange = new EventEmitter<boolean>();
  modules: ModuleKeyValueDto[] = [];
  moduleOptions: ModuleKeyValueDto[] = [];
  iconOptions: PrimeIconOption[] = Object.values(PrimeIcons)
    .filter((icon): icon is string => typeof icon === 'string')
    .map((icon) => ({
      label: icon.replace('pi pi-', ''),
      value: icon
    }))
    .sort((left, right) => left.label.localeCompare(right.label));
  selectModule: ModuleKeyValueDto['key'];
  label: string;
  selectIcon: string = MenuItemCreateDialogComponent.defaultIcon;
  saving = false;

  url = '';

  get isLink(): boolean {
    return this.modules.some((module) => module.key === this.selectModule && module.isLink);
  }

  get canSave(): boolean {
    return !this.saving && !!this.selectModule && (!this.isLink || !!this.url.trim());
  }

  async ngOnInit() {
    this.modules = await this.menu.getModules();
    this.updateModuleOptions();
  }

  /**
   * Restricts the module list to the folder when the item is created at the menu root,
   * since only a folder can be placed there.
   */
  private updateModuleOptions() {
    const isRoot = !this.menuService.contextMenuItem;
    this.moduleOptions = isRoot ? this.modules.filter((module) => module.isFolder) : this.modules;

    if (isRoot && this.moduleOptions.length === 1) {
      this.selectModule = this.moduleOptions[0].key;
      this.onModuleChange(this.selectModule);
    } else if (!this.moduleOptions.some((module) => module.key === this.selectModule)) {
      this.selectModule = undefined;
    }
  }

  onModuleChange(moduleId: number) {
    const module = this.modules.find((item) => item.key === moduleId);
    this.selectIcon = module?.icon || MenuItemCreateDialogComponent.defaultIcon;
  }

  changeVisible() {
    this.visible = !this.visible;
    this.visibleChange.emit(this.visible);
  }

  async save() {
    if (!this.canSave) {
      return;
    }

    const item: AddModuleInstanceDto = {
      moduleId: this.selectModule,
      label: this.label,
      url: this.isLink ? this.url.trim() : null,
      icon: this.selectIcon,
      parentId: this.menuService.contextMenuItem?.moduleInstanceId
    };

    this.saving = true;
    try {
      await this.menuService.addModuleInstance(item);
      await this.menuService.loadMenu();
      this.hide();
    } catch (error) {
      this.msgService.errorFromException(error, 'Unexpected error');
    } finally {
      this.saving = false;
    }
  }

  hide() {
    this.visible = false;
    this.visibleChange.emit(this.visible);
  }

  showDialog() {
    this.url = '';
    this.updateModuleOptions();
    this.visible = true;
    this.visibleChange.emit(this.visible);
  }
}
