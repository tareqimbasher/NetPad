import {Aurelia, Registration} from "aurelia";

import {
    IPaneManager,
    IWindowBootstrapper,
    PaneHost,
    PaneManager
} from "@application";
import {PaneToolbar} from "@application/panes/pane-toolbar";

import {Window} from "@windows/output/window";

export class OutputWindowBootstrapper implements IWindowBootstrapper {
    public getEntry = () => Window;

    public registerServices(app: Aurelia): void {
        app.register(
            Registration.singleton(IPaneManager, PaneManager),
            PaneHost,
            PaneToolbar,
        );
    }
}
