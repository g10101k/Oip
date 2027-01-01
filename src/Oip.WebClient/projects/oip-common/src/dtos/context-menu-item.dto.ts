import { IsActiveMatchOptions, Params, QueryParamsHandling } from '@angular/router';
import { ModuleInstanceDto } from '../api/data-contracts';

export interface ContextMenuItemDto extends ModuleInstanceDto {
  class?: string | string[] | Set<string> | Record<string, boolean> | null;
  command?: (event: { originalEvent: Event; item: ContextMenuItemDto }) => void;
  disabled?: boolean;
  fragment?: string;
  items?: ContextMenuItemDto[] | null;
  preserveFragment?: boolean;
  queryParamsHandling?: QueryParamsHandling | null;
  routerLinkActiveOptions?: { exact: boolean } | IsActiveMatchOptions;
  visible?: boolean;
  skipLocationChange?: boolean;
  queryParams?: Params | null;
  state?: Record<string, unknown>;
  replaceUrl?: boolean;
  badgeClass?: string;
}
