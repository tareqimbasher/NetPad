import {DI} from "aurelia";

import {IPackagesApiClient} from "@application";

export const IPackageService = DI.createInterface<IPackageService>();

export interface IPackageService extends IPackagesApiClient {}
