import {IAurelia, ILogger, Registration} from "aurelia";

import {IIpcGateway, IWindowService, IBackgroundService} from "@application";
import {SignalRIpcGateway} from "@application/events/signalr-ipc-gateway";
import {INativeDialogService} from "@application/dialogs/inative-dialog-service";
import {ISystemService} from "@application/system";

import {BrowserDialogBackgroundService,BrowserNativeDialogService,BrowserSystemService,BrowserWindowBackgroundService,BrowserWindowService} from "@shells/browser/services";
import {IShell} from "@shells/ishell";

/**
 * Configurations for when the app is running in the Browser.
 */
export class BrowserShell implements IShell {
    public configure(appBuilder: IAurelia) {
        appBuilder.register(
            Registration.singleton(IBackgroundService, BrowserDialogBackgroundService),
            Registration.singleton(IBackgroundService, BrowserWindowBackgroundService),
            Registration.transient(IWindowService, BrowserWindowService),
            Registration.singleton(IIpcGateway, SignalRIpcGateway),
            Registration.singleton(INativeDialogService, BrowserNativeDialogService),
            Registration.singleton(ISystemService, BrowserSystemService),
        );

        // Disable default right-click action
        document.addEventListener("contextmenu", (ev) => {
            ev.preventDefault();
            return false;
        });
    }
}
