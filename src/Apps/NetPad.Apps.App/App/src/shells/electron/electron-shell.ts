import {IAurelia, Registration} from "aurelia";

import {IBackgroundService, IIpcGateway, IWindowService, Settings} from "@application";
import {SignalRIpcGateway} from "@application/events/signalr-ipc-gateway";
import {WindowId} from "@application/windowing/window-id";
import {WindowParams} from "@application/windowing/window-params";
import {INativeDialogService} from "@application/dialogs/inative-dialog-service";
import {ISystemService} from "@application/system";

import {IShell} from "@shells/ishell";
import {ElectronDragDropBackgroundService,ElectronEventSync,ElectronNativeDialogService,ElectronSystemService,ElectronWindowService,NativeMainMenuEventHandler} from "@shells/electron/services";

/**
 * Configurations for when the app is running in Electron.
 */
export class ElectronShell implements IShell {
    public configure(appBuilder: IAurelia) {
        appBuilder.register(
            Registration.singleton(IBackgroundService, ElectronEventSync),
            Registration.transient(IWindowService, ElectronWindowService),
            Registration.singleton(IIpcGateway, SignalRIpcGateway),
            Registration.singleton(INativeDialogService, ElectronNativeDialogService),
            Registration.singleton(ISystemService, ElectronSystemService),
        );

        const settings = appBuilder.container.get(Settings);

        if (WindowParams.window === WindowId.Main) {
            appBuilder.register(Registration.singleton(IBackgroundService, ElectronDragDropBackgroundService));

            if (settings.appearance.titlebar.type === "Native") {
                appBuilder.register(Registration.singleton(IBackgroundService, NativeMainMenuEventHandler));
            }
        }
    }
}
