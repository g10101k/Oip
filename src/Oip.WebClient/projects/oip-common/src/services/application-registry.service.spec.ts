import { TestBed } from '@angular/core/testing';
import { ApplicationsApi } from '../api/applications.api';
import { ApplicationRegistryService } from './application-registry.service';

describe('ApplicationRegistryService', () => {
  it('clears the current application when it disappears from the accessible list', async () => {
    const api = jasmine.createSpyObj<ApplicationsApi>('ApplicationsApi', ['getApplicationRegistryItems']);
    const current = { code: 'shell', isCurrent: true };
    const other = { code: 'reports', isCurrent: false };
    api.getApplicationRegistryItems.and.resolveTo([other, current]);
    TestBed.configureTestingModule({
      providers: [ApplicationRegistryService, { provide: ApplicationsApi, useValue: api }]
    });
    const service = TestBed.inject(ApplicationRegistryService);

    await service.loadApplications();
    expect(service.currentApplication).toEqual(current);
    api.getApplicationRegistryItems.and.resolveTo([other]);
    await service.loadApplications();
    expect(service.currentApplication).toBeNull();
    expect(service.applications).toEqual([other]);
  });
});
