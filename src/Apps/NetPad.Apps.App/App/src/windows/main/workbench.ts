import {ITextEditorService} from "@application/editor/itext-editor-service";
import {IMainMenuService} from "@application/main-menu";

import {IWorkAreaService} from "@windows/main/work-area";
import {IStatusbarService} from "@windows/main/statusbar";

export class Workbench {
    constructor(
        @IWorkAreaService readonly workAreaService: IWorkAreaService,
        @IMainMenuService readonly mainMenuService: IMainMenuService,
        @IStatusbarService readonly statusbarService: IStatusbarService,
        @ITextEditorService readonly textEditorService: ITextEditorService,
    ) {
    }
}
