import {optional, resolve} from "aurelia";

import {System, Util} from "@common";
import {ChannelInfo, IIpcGateway, INotificationService, ScriptStatus} from "@application";
import {DialogUtil} from "@application/dialogs/dialog-util";

import {ExcelExportDialog,ExcelService, IExcelExportOptions} from "@windows/main/panes/output-pane/components/excel-export";
import {HtmlExportService} from "@windows/main/panes/output-pane/components/html-export";
import {OutputViewBase} from "@windows/main/panes/output-pane/components/output-view-base";

export class ResultsView extends OutputViewBase {
    private txtUserInput: HTMLInputElement;
    // Resolve if its registered, it's not registered in the popped-out Output window.
    private readonly notificationService = resolve(optional(INotificationService));

    constructor(@IIpcGateway private readonly ipcGateway: IIpcGateway,
                private readonly dialogUtil: DialogUtil,
    ) {
        super();
    }

    public override attached() {
        super.attached();

        const userInputKeyHandler = async (ev: KeyboardEvent) => {
            if (ev.key !== "Enter") {
                return;
            }

            const inputRequest = this.model.inputRequest;
            if (!inputRequest) {
                return;
            }

            await this.ipcGateway.send(
                new ChannelInfo("Respond"),
                inputRequest.commandId,
                inputRequest.userInput);

            this.model.inputRequest = null;
        };

        this.txtUserInput.addEventListener("keydown", userInputKeyHandler);
        this.addDisposable(() => this.txtUserInput.removeEventListener("keydown", userInputKeyHandler));
    }

    private async exportOutputToExcel() {
        if (!this.model) {
            return;
        }

        const dumpContainer = this.model.resultsDumpContainer;

        const groups = Array.from(dumpContainer.element.querySelectorAll(".group"));

        if (!groups.length) {
            const message = "There is no output to export.";
            if (this.notificationService) {
                this.notificationService.notify(message, "Notice");
            } else {
                await this.dialogUtil.alert({title: "Export to Excel", message});
            }
            return;
        }

        const result = await this.dialogUtil.open(ExcelExportDialog);

        if (result?.status !== "ok") {
            return;
        }

        const exportOptions = result.value as IExcelExportOptions;

        const elementsToExport: Element[] = [];
        for (const group of Array.from(dumpContainer.element.querySelectorAll(".group"))) {
            const table = group.querySelector(":scope > table");
            if (table) {
                elementsToExport.push(table);
                continue;
            }

            if (!exportOptions.includeNonTabularData) continue;

            const title = group.querySelector(":scope > .title");
            if (title && group.childElementCount > 1 && group.lastElementChild) {
                elementsToExport.push(group.lastElementChild)
            } else if (!title) {
                elementsToExport.push(group);
            }
        }

        const workbook = ExcelService.export(elementsToExport, exportOptions);

        if (exportOptions.includeCode) {
            const worksheet = workbook.addWorksheet("Code");
            worksheet.getRow(1).height = 2000;
            worksheet.getColumn(1).width = 300;
            const firstCell = worksheet.getCell(1, 1);
            firstCell.alignment = {vertical: "top", horizontal: "left"};
            firstCell.value = this.model.environment.script.code;
        }

        const buffer = (await workbook.xlsx.writeBuffer()) as unknown as Buffer;

        System.downloadFile(
            `${this.model.environment.script.name}_${Util.formatDate(new Date(), "yyyy-MM-dd_HH-mm-ss")}.xlsx`,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            buffer
        );
    }

    private async exportOutputToHtml() {
        if (!this.model) {
            return;
        }

        const name = `${this.model.environment.script.name}_${Util.formatDate(new Date(), "yyyy-MM-dd_HH-mm-ss")}`

        const html = HtmlExportService.export(name, this.dumpContainerWrapper);

        System.downloadTextAsFile(`${name}.html`, "text/html", html);
    }
}
