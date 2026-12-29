import {Aurelia, Registration} from "aurelia";

import {
    ICodeService,
    IPaneManager,
    IWindowBootstrapper,
    PaneHost,
    PaneManager
} from "@application";
import {PaneToolbar} from "@application/panes/pane-toolbar";
import {ITextEditorService} from "@application/editor/itext-editor-service";
import {TextEditorService} from "@application/editor/text-editor-service";
import {CodeService} from "@application/code";

import {Window} from "@windows/code/window";

export class CodeWindowBootstrapper implements IWindowBootstrapper {
    public getEntry = () => Window;

    public registerServices(app: Aurelia): void {
        app.register(
            Registration.singleton(IPaneManager, PaneManager),
            Registration.singleton(ICodeService, CodeService),
            Registration.singleton(ITextEditorService, TextEditorService),
            PaneHost,
            PaneToolbar,
        );
    }
}
