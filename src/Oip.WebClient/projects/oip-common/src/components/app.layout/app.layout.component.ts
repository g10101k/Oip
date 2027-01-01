import { Component, Renderer2, ViewChild, OnDestroy, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { NavigationEnd, Router, RouterModule } from '@angular/router';
import { filter, Subscription } from 'rxjs';
import { AppTopbarComponent } from '../top-bar/top-bar.component';
import { FooterComponent } from '../footer/footer.component';
import { LayoutService } from '../../services/app.layout.service';
import { SidebarComponent } from '../sidebar/sidebar.component';
import { BlockLoaderComponent } from '../block-loader/block-loader.component';
import { MenuApi } from '../../api/menu.api';
import { MenuService } from '../../services/app.menu.service';
import { DefaultSecretsBannerComponent } from '../default-secrets-banner/default-secrets-banner.component';

@Component({
  selector: 'app-layout',
  standalone: true,
  imports: [
    CommonModule,
    AppTopbarComponent,
    SidebarComponent,
    RouterModule,
    FooterComponent,
    BlockLoaderComponent,
    DefaultSecretsBannerComponent
  ],
  template: `
    <div class="layout-wrapper" [ngClass]="containerClass">
      <app-topbar></app-topbar>
      <app-sidebar></app-sidebar>
      <div class="layout-main-container">
        <default-secrets-banner />
        <div class="layout-main">
          <router-outlet></router-outlet>
        </div>
        @if (layoutService.footerVisible()) {
          <app-footer></app-footer>
        }
      </div>
      <div class="layout-mask animate-fadein"></div>
    </div>
    <!-- Outside the wrapper on purpose: the blocker marks the wrapper inert while it is visible. -->
    <block-loader />
  `,
  providers: [MenuService, MenuApi]
})
export class AppLayoutComponent implements OnDestroy {
  protected layoutService = inject(LayoutService);
  protected router = inject(Router);
  protected renderer = inject(Renderer2);
  overlayMenuOpenSubscription: Subscription;

  menuOutsideClickListener: () => void;

  @ViewChild(SidebarComponent) appSidebar!: SidebarComponent;

  @ViewChild(AppTopbarComponent) appTopBar!: AppTopbarComponent;

  constructor() {
    this.overlayMenuOpenSubscription = this.layoutService.overlayOpen$.subscribe(() => {
      if (!this.menuOutsideClickListener) {
        this.menuOutsideClickListener = this.renderer.listen('document', 'click', (event) => {
          if (this.isOutsideClicked(event)) {
            this.hideMenu();
          }
        });
      }

      if (this.layoutService.layoutState().staticMenuMobileActive) {
        this.blockBodyScroll();
      }
    });

    this.router.events.pipe(filter((event) => event instanceof NavigationEnd)).subscribe(() => {
      this.hideMenu();
    });
  }

  isOutsideClicked(event: MouseEvent) {
    const sidebarEl = document.querySelector('.layout-sidebar');
    const topbarEl = document.querySelector('.layout-menu-button');
    const eventTarget = event.target as Node;

    return !(
      sidebarEl?.isSameNode(eventTarget) ||
      sidebarEl?.contains(eventTarget) ||
      topbarEl?.isSameNode(eventTarget) ||
      topbarEl?.contains(eventTarget)
    );
  }

  hideMenu() {
    this.layoutService.layoutState.update((prev) => ({
      ...prev,
      overlayMenuActive: false,
      staticMenuMobileActive: false,
      menuHoverActive: false
    }));
    if (this.menuOutsideClickListener) {
      this.menuOutsideClickListener();
      this.menuOutsideClickListener = null;
    }
    this.unblockBodyScroll();
  }

  blockBodyScroll(): void {
    if (document.body.classList) {
      document.body.classList.add('blocked-scroll');
    } else {
      document.body.className += ' blocked-scroll';
    }
  }

  unblockBodyScroll(): void {
    if (document.body.classList) {
      document.body.classList.remove('blocked-scroll');
    } else {
      document.body.className = document.body.className.replace(
        new RegExp('(^|\\b)' + 'blocked-scroll'.split(' ').join('|') + '(\\b|$)', 'gi'),
        ' '
      );
    }
  }

  get containerClass() {
    return {
      'layout-overlay': this.layoutService.layoutConfig().menuMode === 'overlay',
      'layout-static': this.layoutService.layoutConfig().menuMode === 'static',
      'layout-static-inactive':
        this.layoutService.layoutState().staticMenuDesktopInactive &&
        this.layoutService.layoutConfig().menuMode === 'static',
      'layout-overlay-active': this.layoutService.layoutState().overlayMenuActive,
      'layout-mobile-active': this.layoutService.layoutState().staticMenuMobileActive
    };
  }

  ngOnDestroy() {
    if (this.overlayMenuOpenSubscription) {
      this.overlayMenuOpenSubscription.unsubscribe();
    }

    if (this.menuOutsideClickListener) {
      this.menuOutsideClickListener();
    }
  }
}
