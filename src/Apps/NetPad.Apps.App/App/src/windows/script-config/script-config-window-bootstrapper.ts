import {Aurelia, Registration} from "aurelia";

import {
    IAssemblyService,
    IBackgroundService,
    IPackageService,
    IScriptService,
    IWindowBootstrapper,
    IWindowDestinations,
} from "@application";
import {AssemblyService} from "@application/assemblies";
import {PackageService} from "@application/packages/package-service";
import {ScriptService} from "@application/scripts/script-service";
import {WindowDestinationBackgroundService} from "@application/windowing/window-destination-background-service";

import {Window} from "@windows/script-config/window";
import {ConfigStore} from "@windows/script-config/config-store";

export class ScriptConfigWindowBootstrapper implements IWindowBootstrapper {
    public getEntry = () => Window;

    public registerServices(app: Aurelia): void {
        app.register(
            Registration.singleton(IScriptService, ScriptService),
            Registration.singleton(IAssemblyService, AssemblyService),
            Registration.singleton(IPackageService, PackageService),
            Registration.singleton(ConfigStore, ConfigStore),
            Registration.aliasTo(ConfigStore, IWindowDestinations),
            Registration.singleton(IBackgroundService, WindowDestinationBackgroundService),
        );
    }
}

