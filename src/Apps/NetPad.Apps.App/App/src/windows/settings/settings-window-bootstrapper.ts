import {Aurelia, Registration} from "aurelia";

import {IBackgroundService, IPackageService, IWindowBootstrapper, IWindowDestinations} from "@application";
import {PackageService} from "@application/packages/package-service";
import {WindowDestinationBackgroundService} from "@application/windowing/window-destination-background-service";

import {Window} from "@windows/settings/window";
import {SettingsStore} from "@windows/settings/settings-store";

export class SettingsWindowBootstrapper implements IWindowBootstrapper {
    public getEntry = () => Window;

    public registerServices(app: Aurelia): void {
        app.register(
            Registration.singleton(IPackageService, PackageService),
            Registration.singleton(SettingsStore, SettingsStore),
            Registration.aliasTo(SettingsStore, IWindowDestinations),
            Registration.singleton(IBackgroundService, WindowDestinationBackgroundService),
        );
    }
}
