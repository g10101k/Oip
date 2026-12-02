/* eslint-disable */
/* tslint:disable */
// @ts-nocheck

import { Injectable } from "@angular/core";
import { ApiExceptionResponse, LinkModuleSettings } from "./data-contracts";
import { HttpClient, RequestParams } from "./http-client";

@Injectable()
export class LinkModuleApi<
  SecurityDataType = unknown,
> extends HttpClient<SecurityDataType> {
  getModuleInstanceSettings = (params: RequestParams = {}) =>
    this.request<LinkModuleSettings, ApiExceptionResponse>({
      path: `/api/link-module/get-module-instance-settings`,
      method: "GET",
      secure: true,
      format: "json",
      ...params,
    });
}
