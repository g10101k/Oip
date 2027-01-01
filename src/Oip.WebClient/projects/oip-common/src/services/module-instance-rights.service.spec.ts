import { TestBed } from '@angular/core/testing';
import { BehaviorSubject } from 'rxjs';
import { MenuApi } from '../api/menu.api';
import { ModuleInstanceRightsService } from './module-instance-rights.service';
import { AuthPayload, SecurityService } from './security.service';

describe('ModuleInstanceRightsService', () => {
  const identity = (user: string, roles: string[]): AuthPayload => ({
    preferred_username: user,
    roles,
    realm_access: { roles }
  });
  let menu: jasmine.SpyObj<MenuApi>;
  let service: ModuleInstanceRightsService;
  let payload: BehaviorSubject<AuthPayload | null>;

  beforeEach(() => {
    menu = jasmine.createSpyObj<MenuApi>('MenuApi', ['getModuleInstanceRights']);
    payload = new BehaviorSubject(identity('alice', ['staff', 'readers']));
    TestBed.configureTestingModule({
      providers: [
        ModuleInstanceRightsService,
        { provide: MenuApi, useValue: menu },
        { provide: SecurityService, useValue: { payload } }
      ]
    });
    service = TestBed.inject(ModuleInstanceRightsService);
  });

  it('caches rights by instance and ignores changes in role order', async () => {
    menu.getModuleInstanceRights.and.resolveTo(['read']);
    expect(await service.canRead(1)).toBeTrue();
    payload.next(identity('alice', ['readers', 'staff']));
    expect(await service.canRead(1)).toBeTrue();
    menu.getModuleInstanceRights.and.resolveTo([]);
    expect(await service.canRead(2)).toBeFalse();
    expect(menu.getModuleInstanceRights).toHaveBeenCalledTimes(2);
  });

  it('discards cached grants when another user signs in with the same roles', async () => {
    menu.getModuleInstanceRights.and.resolveTo(['read']);
    expect(await service.canRead(42)).toBeTrue();
    menu.getModuleInstanceRights.and.resolveTo([]);
    payload.next(identity('bob', ['staff', 'readers']));
    expect(await service.canRead(42)).toBeFalse();
  });
});
