import {DI} from "aurelia";

import {IUserSecretsApiClient} from "@application";

export const IUserSecretService = DI.createInterface<IUserSecretService>();

export interface IUserSecretService extends IUserSecretsApiClient {}
