import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { BehaviorSubject } from 'rxjs';
import { MenuApi } from '../api/menu.api';
import { AuthPayload, SecurityService } from './security.service';
import { StartPageService } from './start-page.service';

describe('StartPageService', () => {
  let menu: jasmine.SpyObj<MenuApi>;
  let service: StartPageService;
  let payload: BehaviorSubject<AuthPayload | null>;

  beforeEach(() => {
    menu = jasmine.createSpyObj<MenuApi>('MenuApi', ['get']);
    payload = new BehaviorSubject<AuthPayload | null>(null);
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: MenuApi, useValue: menu },
        { provide: SecurityService, useValue: { payload } }
      ]
    });
    service = TestBed.inject(StartPageService);
  });

  it('prefers the selected leaf within a folder over the first available route', async () => {
    menu.get.and.resolveTo([
      { order: 1, routerLink: ['/dashboard'] },
      { order: 2, isFolder: true, items: [{ isStart: true, routerLink: ['/reports', '42'] }] }
    ]);

    expect(TestBed.inject(Router).serializeUrl(await service.resolveStartUrl())).toBe('/reports/42');
  });

  it('falls back to the first navigable leaf in menu order', async () => {
    menu.get.and.resolveTo([
      { order: 3, routerLink: ['/last'] },
      { order: 0, routerLink: ['/'], isStart: true },
      { order: 1, separator: true, routerLink: ['/separator'] },
      { order: 2, routerLink: ['/first'] }
    ]);

    expect(TestBed.inject(Router).serializeUrl(await service.resolveStartUrl())).toBe('/first');
  });

  it('shares pending requests and refreshes the menu when roles change', async () => {
    menu.get.and.resolveTo([]);
    payload.next({ preferred_username: 'alice', roles: [], realm_access: { roles: ['staff'] } });
    const first = service.resolveStartUrl();
    expect(service.resolveStartUrl()).toBe(first);
    expect(await first).toBeNull();

    payload.next({ preferred_username: 'alice', roles: [], realm_access: { roles: ['admin'] } });
    await service.resolveStartUrl();
    expect(menu.get).toHaveBeenCalledTimes(2);
  });

  it('allows a retry after the menu request fails', async () => {
    menu.get.and.rejectWith(new Error('offline'));
    await expectAsync(service.resolveStartUrl()).toBeRejectedWithError('offline');
    menu.get.and.resolveTo([]);
    expect(await service.resolveStartUrl()).toBeNull();
    expect(menu.get).toHaveBeenCalledTimes(2);
  });
});
