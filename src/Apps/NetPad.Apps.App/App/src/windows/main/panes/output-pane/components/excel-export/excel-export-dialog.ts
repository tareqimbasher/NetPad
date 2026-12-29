import {Dialog} from "@application/dialogs/dialog";

import {IExcelExportOptions} from "@windows/main/panes/output-pane/components/excel-export/excel-service";

interface IColorOption {
    text?: string,
    color?: string,
    isSelector?: boolean
}

interface IColorOptions {
    selected?: IColorOption,
    options: IColorOption[]
}

export class ExcelExportDialog extends Dialog<void> {
    public showAdvancedOptions = false
    public options: IExcelExportOptions = {
        includeCode: true,
        sheetPerOutputItem: true,
        includeNonTabularData: true,
    };

    public headerBackgroundOptions: IColorOptions = {
        selected: undefined,
        options: [
            {text: "Default", color: undefined},
            {text: "Custom", isSelector: true, color: "#6a5bd6"},
        ]
    }

    public headerForegroundOptions: IColorOptions = {
        selected: undefined,
        options: [
            {text: "Default", color: undefined},
            {text: "Custom", isSelector: true, color: "#ffffff"},
        ]
    }

    constructor() {
        super();

        this.headerBackgroundOptions.selected = this.headerBackgroundOptions.options[1];
        this.headerForegroundOptions.selected = this.headerForegroundOptions.options[1];
    }

    public async export() {
        if (this.headerBackgroundOptions.selected?.color)
            this.options.headerBackgroundColor = this.headerBackgroundOptions.selected.color;

        if (this.headerForegroundOptions.selected?.color)
            this.options.headerForegroundColor = this.headerForegroundOptions.selected.color;

        await this.ok(this.options);
    }
}
