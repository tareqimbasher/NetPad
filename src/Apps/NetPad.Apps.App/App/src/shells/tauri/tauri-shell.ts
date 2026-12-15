import {IAurelia, Registration} from "aurelia";

import {IBackgroundService, IIpcGateway, IWindowService, Settings} from "@application";
import {SignalRIpcGateway} from "@application/events/signalr-ipc-gateway";
import {WindowId} from "@application/windowing/window-id";
import {WindowParams} from "@application/windowing/window-params";
import {INativeDialogService} from "@application/dialogs/inative-dialog-service";
import {ISystemService} from "@application/system";

import {IShell} from "@shells/ishell";
import {NativeMainMenuEventHandler,TauriDialogBackgroundService,TauriDownloadNoticeBackgroundService,TauriDragDropBackgroundService,TauriNativeDialogService,TauriSystemService,TauriWindowBackgroundService,TauriWindowService} from "@shells/tauri/services";

export class TauriShell implements IShell {
    public configure(appBuilder: IAurelia): void {
        appBuilder.register(
            Registration.singleton(IBackgroundService, TauriDialogBackgroundService),
            Registration.singleton(IBackgroundService, TauriWindowBackgroundService),
            Registration.transient(IWindowService, TauriWindowService),
            Registration.singleton(IIpcGateway, SignalRIpcGateway),
            Registration.singleton(INativeDialogService, TauriNativeDialogService),
            Registration.singleton(ISystemService, TauriSystemService),
        );

        if (WindowParams.window === WindowId.Main) {
            appBuilder.register(
                Registration.singleton(IBackgroundService, TauriDragDropBackgroundService),
                Registration.singleton(IBackgroundService, TauriDownloadNoticeBackgroundService),
            );

            const settings = appBuilder.container.get(Settings);

            if (settings.appearance.titlebar.type === "Native") {
                appBuilder.register(Registration.singleton(IBackgroundService, NativeMainMenuEventHandler));
            }
        }

        // Disable default right-click action
        document.addEventListener("contextmenu", (ev) => {
            ev.preventDefault();
            return false;
        });
    }
}
