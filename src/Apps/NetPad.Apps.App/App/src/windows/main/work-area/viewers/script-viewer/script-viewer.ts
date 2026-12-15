import {ILogger} from "aurelia";

import {ITextEditor} from "@application/editor/text-editor";
import {TextEditorCursorPositionStatusbarItem} from "@application/editor/text-editor-cursor-position-statusbar-item";
import {DragAndDropBase} from "@application/dnd";
import {VimStatusbarItem} from "@application/editor/vim";


import {ViewableObject,Viewer} from "@windows/main/work-area/viewers";
import {ViewableScriptDocument} from "@windows/main/work-area/viewers/script-viewer/viewable-script-document";
import {Workbench} from "@windows/main";

export class ScriptViewer extends Viewer {
    public editor: ITextEditor;

    constructor(
        private readonly workbench: Workbench,
        @ILogger logger: ILogger
    ) {
        super(logger);
    }

    public attached() {
        if (this.viewable && (!this.editor.active || this.editor.active.id !== this.viewable.id)) {
            this.open(this.viewable as ViewableScriptDocument);
        }

        this.workbench.statusbarService.addItem(TextEditorCursorPositionStatusbarItem, "right");
        this.addDisposable(() => this.workbench.statusbarService.removeItem(TextEditorCursorPositionStatusbarItem));

        this.workbench.statusbarService.addItem(VimStatusbarItem, "left");
        this.addDisposable(() => this.workbench.statusbarService.removeItem(VimStatusbarItem));
    }

    public override canOpen(viewableDocument: ViewableObject): boolean {
        return viewableDocument instanceof ViewableScriptDocument;
    }

    public open(viewableDocument: ViewableScriptDocument) {
        if (!this.canOpen(viewableDocument)) {
            this.logger.error(`Cannot open script document`, viewableDocument);
            return;
        }

        this.viewable = viewableDocument;

        const logger = this.logger.scopeTo(viewableDocument.toString());

        // This method can be called before the editor is attached
        if (this.editor) {
            logger.debug("Opening script document in editor");
            this.editor.open(viewableDocument.textDocument);
        } else {
            logger.debug("Editor not ready yet, will not open script document in editor");
        }
    }

    public close(viewableDocument: ViewableScriptDocument) {
        const logger = this.logger.scopeTo(viewableDocument.toString());
        logger.debug(`Closing script document`);
        this.editor.close(viewableDocument.textDocument.id);
    }

    public itemDropped(event: DragEvent) {
        const dnd = DragAndDropBase.getFromEventData(event);

        if (this.viewable?.canHandleDrop(dnd)) {
            this.viewable.handleDrop(dnd as DragAndDropBase);
        }
    }
}
