export enum ModuleKind {
  Core = "Core",
  Iframe = "Iframe",
  Extension = "Extension",
}

export enum DefaultSecretFindingKind {
  ShippedDefault = "ShippedDefault",
  Missing = "Missing",
}

export interface AddModuleInstanceDto {
  moduleId?: number;
  label?: string | null;
  icon?: string | null;
  parentId?: number | null;
  viewRoles?: string[] | null;
  url?: string | null;
}

export interface ApiExceptionResponse {
  title?: string | null;
  message?: string | null;
  statusCode?: number;
  stackTrace?: string | null;
}

export interface AuthCsrfTokenResponse {
  token?: string | null;
  headerName?: string | null;
}

export interface AuthSessionDto {
  sessionId: string | null;
  userId?: string | null;
  userName?: string | null;
  displayName?: string | null;
  email?: string | null;
  createdUtc?: Date | null;
  lastActivityUtc?: Date | null;
  expiresUtc?: Date | null;
  ipAddress?: string | null;
  userAgent?: string | null;
  isCurrent?: boolean;
}

export interface AuthSessionResponse {
  isAuthenticated?: boolean;
  userName?: string | null;
  displayName?: string | null;
  email?: string | null;
  roles?: string[] | null;
}

export interface CryptRequest {
  message?: string | null;
}

export interface DefaultSecretFindingResponse {
  configKey?: string | null;
  kind?: DefaultSecretFindingKind;
  environmentVariable?: string | null;
}

export interface DefaultSecretsReportResponse {
  hasFindings?: boolean;
  checkedCount?: number;
  showBanner?: boolean;
  findings?: DefaultSecretFindingResponse[] | null;
}

export interface DeleteAuthSessionsResponse {
  deletedCount?: number;
}

export interface EditModuleInstanceDto {
  moduleInstanceId?: number;
  label?: string | null;
  icon?: string | null;
  parentId?: number | null;
  viewRoles?: string[] | null;
  moduleId?: number | null;
  url?: string | null;
}

export interface ExistModuleDto {
  moduleId?: number;
  name?: string | null;
  currentlyLoaded?: boolean;
}

export interface FolderModuleSettings {
  html?: string | null;
}

export interface IframeModuleSettings {
  url?: string | null;
}

export type LinkModuleSettings = object;

export interface ModuleDeleteRequest {
  moduleId?: number;
}

export interface ModuleDto {
  moduleId?: number;
  name?: string | null;
  settings?: string | null;
  kind?: ModuleKind;
  manifestUrl?: string | null;
  extensionKey?: string | null;
  loadType?: string | null;
  elementName?: string | null;
  scriptUrl?: string | null;
  remoteEntryUrl?: string | null;
  exposedModule?: string | null;
  componentName?: string | null;
  apiBaseUrl?: string | null;
  version?: string | null;
  moduleSecurities?: ModuleSecurityDto[] | null;
}

export interface ModuleInstanceDto {
  moduleInstanceId?: number;
  moduleId?: number;
  label?: string | null;
  icon?: string | null;
  routerLink?: string[] | null;
  url?: string | null;
  target?: string | null;
  settings?: string | null;
  items?: ModuleInstanceDto[] | null;
  securities?: string[] | null;
  parentId?: number | null;
  order?: number;
  separator?: boolean;
  isStart?: boolean;
  isFolder?: boolean;
}

export interface ModuleKeyValueDto {
  key?: number;
  value?: string | null;
  icon?: string | null;
  isFolder?: boolean;
  isLink?: boolean;
}

export interface ModuleSecurityDto {
  right: string | null;
  role: string | null;
}

export interface RegisterExtensionModuleRequest {
  manifestUrl?: string | null;
}

export interface SiteCustomization {
  css: string;
  javaScript: string;
  faviconBase64?: string | null;
  logoBase64: string | null;
  palette?: SitePalette;
}

export interface SitePalette {
  preset?: string | null;
  primary?: string | null;
  surface?: string | null;
}

export interface UpdateExtensionModuleRequest {
  manifestUrl?: string | null;
}

export interface GetAuthSessionsParams {
  userId?: string;
}

export interface DeleteAuthSessionParams {
  sessionId: string;
}

export interface DeleteAuthSessionsByUserParams {
  userId: string;
}

export interface GetExtensionModuleByKeyParams {
  extensionKey: string;
}

export interface UpdateExtensionModuleParams {
  id: number;
}

export interface DeleteExtensionModuleParams {
  id: number;
}

export interface SetStartModuleParams {
  id: number;
}

export interface GetModuleInstanceRightsParams {
  id?: number;
}

export interface DeleteModuleInstanceParams {
  id?: number;
}

export interface CopyModuleInstanceParams {
  id: number;
}

export interface ChangeOrderParams {
  firstModuleId?: number;
  secondModuleId?: number;
}

export interface CreateAuthSessionParams {
  returnUrl?: string;
}
