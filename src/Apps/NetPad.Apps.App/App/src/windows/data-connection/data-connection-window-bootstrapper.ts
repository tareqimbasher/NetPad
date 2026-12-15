import {Aurelia, Registration} from "aurelia";

import {IBackgroundService, IDataConnectionService, IWindowBootstrapper, IWindowDestinations} from "@application";
import {DataConnectionService} from "@application/data-connections";
import {WindowDestinationBackgroundService} from "@application/windowing/window-destination-background-service";

import {Window} from "@windows/data-connection/window";
import {ConnectionWindowDestinations} from "@windows/data-connection/connection-window-destinations";

export class DataConnectionWindowBootstrapper implements IWindowBootstrapper {
    public getEntry = () => Window;

    public registerServices(app: Aurelia): void {
        app.register(
            Registration.transient(IDataConnectionService, DataConnectionService),
            Registration.singleton(IWindowDestinations, ConnectionWindowDestinations),
            Registration.singleton(IBackgroundService, WindowDestinationBackgroundService),
        );
    }
}
