import {AppTask, Aurelia, IContainer, ILogger, Registration} from "aurelia";

import {
    EditorActionPaletteSource,
    IActionProvider,
    IAppService,
    IBackgroundService,
    ICodeService,
    ICompletionItemProvider,
    IDataConnectionService,
    IPaletteSource,
    IPaneManager,
    IScriptService,
    IUserSecretService,
    IWindowBootstrapper,
    INotificationService,
    NotificationService,
    NotificationToasts,
    PaneHost,
    PaneManager,
    PaneRail,
    ScriptPaletteSource,
    Settings,
} from "@application";
import {ITextEditorService} from "@application/editor/itext-editor-service";
import {ITextEditor, TextEditor} from "@application/editor/text-editor";
import {TextEditorService} from "@application/editor/text-editor-service";
import {IMainMenuService,MainMenuService} from "@application/main-menu";
import {AppWindows} from "@application/windowing/app-windows";
import {DialogUtil} from "@application/dialogs/dialog-util";
import {DialogBackgroundService} from "@application/background-services/dialog-background-service";
import {QuickStartDialog} from "@application/app/quick-start-dialog";
import {WhatsNew} from "@application/app/whats-new";
import {PaneToolbar} from "@application/panes/pane-toolbar";
import {CodeService} from "@application/code";
import {DataConnectionService} from "@application/data-connections";
import {ScriptService} from "@application/scripts/script-service";
import {DataConnectionName} from "@application/data-connections/data-connection-name";
import {BuiltinActionProvider,BuiltinCSharpCompletionProvider,BuiltinSqlCompletionProvider} from "@application/editor/providers";
import {UserSecretService} from "@application/user-secrets";

import {ScriptViewer} from "@windows/main/work-area/viewers/script-viewer/script-viewer";
import {ViewableScriptDocument} from "@windows/main/work-area/viewers/script-viewer/viewable-script-document";
import {IViewerRegistry, ViewerRegistry} from "@windows/main/work-area/viewers";
import {IWorkAreaService, WorkAreaService} from "@windows/main/work-area";
import {IStatusbarService, StatusbarService} from "@windows/main/statusbar";
import {Window} from "@windows/main/window";
import {Workbench} from "@windows/main/workbench";

export class MainWindowBootstrapper implements IWindowBootstrapper {
    constructor(private readonly logger: ILogger) {
    }

    public getEntry = () => Window;

    public registerServices(app: Aurelia): void {
        app.register(
            Registration.singleton(AppWindows, AppWindows),
            Registration.singleton(IScriptService, ScriptService),
            Registration.singleton(ITextEditorService, TextEditorService),
            Registration.singleton(ICodeService, CodeService),
            Registration.singleton(IUserSecretService, UserSecretService),
            Registration.singleton(IDataConnectionService, DataConnectionService),
            Registration.singleton(IBackgroundService, DialogBackgroundService),
            Registration.singleton(IWorkAreaService, WorkAreaService),
            Registration.singleton(IViewerRegistry, ViewerRegistry),
            Registration.singleton(IMainMenuService, MainMenuService),
            Registration.singleton(IStatusbarService, StatusbarService),
            Registration.singleton(INotificationService, NotificationService),
            Registration.singleton(Workbench, Workbench),
            Registration.transient(ITextEditor, TextEditor),
            Registration.singleton(IPaneManager, PaneManager),
            Registration.singleton(IActionProvider, BuiltinActionProvider),
            Registration.singleton(IPaletteSource, ScriptPaletteSource),
            Registration.singleton(IPaletteSource, EditorActionPaletteSource),
            Registration.singleton(ICompletionItemProvider, BuiltinCSharpCompletionProvider),
            Registration.singleton(ICompletionItemProvider, BuiltinSqlCompletionProvider),
            PaneHost,
            PaneRail,
            PaneToolbar,
            DataConnectionName,
            NotificationToasts,

            // App startup task
            AppTask.activated(IContainer, async container => {
                // Eagerly create the notification service so it subscribes to status messages early.
                const notificationService = container.get(INotificationService);

                const appService = container.get(IAppService);
                await appService.notifyClientAppIsReady();

                // Record the version on every launch, but don't announce it on the first one, which shows the quick
                // start instead.
                const firstVisit = QuickStartDialog.isFirstVisit();
                await WhatsNew.recordVersion(appService, notificationService, !firstVisit);

                if (firstVisit) {
                    await QuickStartDialog.show(container.get(DialogUtil));
                }

                const settings = container.get(Settings);
                if (settings.autoCheckUpdates) {
                    appService.checkForUpdates();
                }
            })
        );

        try {
            this.registerPlugins(app.container);
        } catch (ex) {
            this.logger.error(`Error occurred while registering plugins`, ex);
        }

        try {
            this.registerBuiltInViewers(app.container);
        } catch (ex) {
            this.logger.error(`Error occurred while registering built-in viewers`, ex);
        }
    }

    private registerBuiltInViewers(container: IContainer) {
        const registry = container.get(IViewerRegistry);
        registry.register({
            id: "script",
            viewerClass: ScriptViewer,
            canHandle: v => v instanceof ViewableScriptDocument
        });
    }

    private registerPlugins(container: IContainer) {
        const requireContext = require.context('@plugins', true, /plugin\.ts$/);

        const pluginPaths = requireContext
            .keys()
            .filter((k: string) => {
                // For a plugin.ts file in "@plugins/plugin-dir/plugin.ts", require.context will return:
                // 1. "@plugins/plugin-dir/plugin.ts"
                // 2. "@windows/main/plugin-dir/plugin.ts"
                // 3. "@plugins/plugin-dir/plugin.ts"
                //
                // We only want the one that starts with "@plugins"
                const startsWithPluginsRoot = k.startsWith("@plugins");

                // We don't want plugin.ts files that are not direct descendants of @plugins/plugin-dir/
                const directDescendantOfPluginDir = k
                    .replaceAll("\\", "/")
                    .split("/")
                    .length === 3;

                return startsWithPluginsRoot && directDescendantOfPluginDir;
            });

        for (const pluginPath of pluginPaths) {
            try {
                const plugin = requireContext(pluginPath);
                if (plugin.configure) {
                    plugin.configure(container);
                    this.logger.info(`Loaded plugin: ${pluginPath}`);
                }
            } catch (ex) {
                this.logger.error(`Could not load plugin: ${pluginPath}`, ex);
            }
        }
    }
}
