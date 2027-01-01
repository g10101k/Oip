import { Injectable, Type, InjectionToken, inject } from '@angular/core';
import { LogoComponent } from '../components/logo/logo.component';
import { Provider } from '@angular/core';

export const LOGO_COMPONENT_TOKEN = new InjectionToken<Type<unknown>>('LOGO_COMPONENT_TOKEN');

/**
 * @deprecated This method will be removed in version 0.17.0. Use the built-in Customization page. Open the Logo tab to change the site logo.
 */
export function provideLogoComponent(component: Type<unknown>): Provider {
  return {
    provide: LOGO_COMPONENT_TOKEN,
    useValue: component
  };
}

@Injectable({ providedIn: 'root' })
export class LogoService {
  private customLogoComponent = inject(LOGO_COMPONENT_TOKEN, { optional: true });

  getLogoComponent(): Type<unknown> {
    return this.customLogoComponent || LogoComponent;
  }
}
