import { HttpClient } from '@angular/common/http';
import { Injectable, OnDestroy, inject } from '@angular/core';
import { BehaviorSubject, Observable, ReplaySubject, firstValueFrom, of } from 'rxjs';
import { catchError, distinctUntilChanged, filter, tap } from 'rxjs/operators';

type RefreshCustomParams = { [key: string]: string | number | boolean };

export type AuthSessionRefreshResult = {
  isAuthenticated: boolean;
  userData: CurrentUser | null;
};

export type AuthCsrfToken = {
  token: string;
  headerName: string;
};

type AuthSessionResponse = {
  isAuthenticated: boolean;
  userName?: string;
  displayName?: string;
  email?: string;
  roles: string[];
};

export type AuthPayload = CurrentUser & { realm_access: { roles: string[] } };

export type CurrentUser = {
  sub?: string;
  userName?: string;
  displayName?: string;
  email?: string;
  roles: string[];
  preferred_username?: string;
  name?: string;
  given_name?: string;
  family_name?: string;
};

export abstract class SecurityService {
  abstract auth(): void;

  abstract logout(): void;

  abstract isAuthenticated(): Observable<boolean>;

  abstract getAccessToken(): Observable<string>;

  abstract isTokenExpired(): Observable<boolean>;

  abstract getCurrentUser(): CurrentUser | null;

  abstract getCurrentUser$(): Observable<CurrentUser | null>;

  abstract forceRefreshSession(
    customParams?: RefreshCustomParams,
    configId?: string
  ): Observable<AuthSessionRefreshResult>;

  abstract getCsrfToken(): Observable<AuthCsrfToken | null>;

  abstract isAdmin(): boolean;

  abstract authorize(returnUrl?: string): void;

  abstract payload: BehaviorSubject<AuthPayload | null>;
}

@Injectable()
export class BffSecurityService implements OnDestroy, SecurityService {
  public static readonly authorizeAfterLogoutReturnUrlKey = 'oip.authorizeAfterLogoutReturnUrl';

  private readonly http = inject(HttpClient);
  private readonly authenticated = new BehaviorSubject<boolean | null>(null);
  private readonly currentUser = new BehaviorSubject<CurrentUser | null>(null);
  private readonly csrfToken = new ReplaySubject<AuthCsrfToken | null>(1);

  public readonly payload = new BehaviorSubject<AuthPayload | null>(null);

  auth(): void {
    this.http
      .get<AuthSessionResponse>(this.buildUrl('api/security/get-current-auth-session'), {
        withCredentials: true
      })
      .pipe(
        tap((session) => this.applySession(session)),
        catchError(() => {
          this.applyAnonymousSession();
          return of(null);
        })
      )
      .subscribe();
  }

  logout(): void {
    firstValueFrom(this.getCsrfToken()).then((csrfToken) => {
      this.storeAuthorizeAfterLogoutReturnUrl();

      const form = this.createPostForm(this.buildUrl('api/security/delete-auth-session'));
      if (csrfToken?.token) {
        const tokenInput = document.createElement('input');
        tokenInput.type = 'hidden';
        tokenInput.name = '__RequestVerificationToken';
        tokenInput.value = csrfToken.token;
        form.appendChild(tokenInput);
      }
      document.body.appendChild(form);
      form.submit();
    });
  }

  isAuthenticated(): Observable<boolean> {
    return this.authenticated.asObservable().pipe(
      filter((value): value is boolean => value !== null),
      distinctUntilChanged()
    );
  }

  getAccessToken(): Observable<string> {
    return of('');
  }

  isTokenExpired(): Observable<boolean> {
    return of(false);
  }

  getCurrentUser(): CurrentUser | null {
    return this.currentUser.getValue();
  }

  getCurrentUser$(): Observable<CurrentUser | null> {
    return this.currentUser.asObservable();
  }

  forceRefreshSession(): Observable<AuthSessionRefreshResult> {
    this.auth();
    return of({
      isAuthenticated: this.authenticated.getValue() === true,
      userData: this.currentUser.getValue()
    });
  }

  getCsrfToken(): Observable<AuthCsrfToken | null> {
    this.http
      .get<AuthCsrfToken>(this.buildUrl('api/security/get-auth-csrf-token'), {
        withCredentials: true
      })
      .pipe(catchError(() => of(null)))
      .subscribe((token) => this.csrfToken.next(token));

    return this.csrfToken.asObservable();
  }

  isAdmin(): boolean {
    return this.payload.getValue()?.realm_access?.roles?.includes('admin') ?? false;
  }

  authorize(returnUrl?: string): void {
    const normalizedReturnUrl = this.normalizeReturnUrl(returnUrl);
    this.replaceWithUnauthorizedUrl(normalizedReturnUrl);

    // The return url travels with the request: when a guard rejects the initial navigation, the router
    // resets the address after this call, so the page address sent as Referer no longer carries it.
    const form = this.createPostForm(
      this.buildUrl(`api/security/create-auth-session?returnUrl=${encodeURIComponent(normalizedReturnUrl)}`)
    );
    document.body.appendChild(form);
    form.submit();
  }

  ngOnDestroy(): void {
    this.authenticated.complete();
    this.currentUser.complete();
    this.payload.complete();
  }

  private applySession(session: AuthSessionResponse): void {
    const roles = session.roles ?? [];
    const user = this.createCurrentUser(session, roles);

    this.authenticated.next(session.isAuthenticated);
    this.currentUser.next(user);
    this.payload.next({ realm_access: { roles }, ...user });
  }

  private createCurrentUser(session: AuthSessionResponse, roles: string[]): CurrentUser {
    const displayName = session.displayName || session.userName || session.email;
    const nameParts = this.splitDisplayName(displayName);

    return {
      userName: session.userName,
      displayName,
      email: session.email,
      roles,
      preferred_username: session.userName,
      name: displayName,
      given_name: nameParts.givenName,
      family_name: nameParts.familyName
    };
  }

  private splitDisplayName(displayName?: string): { givenName?: string; familyName?: string } {
    const parts = displayName?.trim().split(/\s+/).filter(Boolean) ?? [];

    return {
      givenName: parts[0],
      familyName: parts.length > 1 ? parts.slice(1).join(' ') : undefined
    };
  }

  private applyAnonymousSession(): void {
    this.authenticated.next(false);
    this.currentUser.next(null);
    this.payload.next(null);
    this.csrfToken.next(null);
  }

  private createPostForm(action: string): HTMLFormElement {
    const form = document.createElement('form');
    form.method = 'post';
    form.action = action;
    form.style.display = 'none';
    return form;
  }

  private normalizeReturnUrl(returnUrl?: string): string {
    const candidate = returnUrl?.trim();
    if (!candidate || candidate.includes('\\') || [...candidate].some((char) => char < ' ' || char === '\u007f')) {
      return '/';
    }

    if (!candidate.startsWith('/') || candidate.startsWith('//')) {
      return '/';
    }

    try {
      const url = new URL(candidate, window.location.origin);
      if (url.origin !== window.location.origin) {
        return '/';
      }

      const normalizedUrl = `${url.pathname}${url.search}${url.hash}`;
      return normalizedUrl.startsWith('/unauthorized') ? '/' : normalizedUrl;
    } catch {
      return '/';
    }
  }

  private replaceWithUnauthorizedUrl(returnUrl: string): void {
    const unauthorizedUrl = new URL('unauthorized', this.getBaseUrl());
    unauthorizedUrl.searchParams.set('returnUrl', returnUrl);

    history.replaceState(history.state, '', `${unauthorizedUrl.pathname}${unauthorizedUrl.search}`);
  }

  private storeAuthorizeAfterLogoutReturnUrl(): void {
    sessionStorage.setItem(
      BffSecurityService.authorizeAfterLogoutReturnUrlKey,
      this.normalizeReturnUrl(`${window.location.pathname}${window.location.search}${window.location.hash}`)
    );
  }

  private buildUrl(path: string): string {
    return `${this.getBaseUrl()}${path}`;
  }

  private getBaseUrl(): string {
    const baseUrl = document.getElementsByTagName('base')[0].href;
    return baseUrl.endsWith('/') ? baseUrl : `${baseUrl}/`;
  }
}
