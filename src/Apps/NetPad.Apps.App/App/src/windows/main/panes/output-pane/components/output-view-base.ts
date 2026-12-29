import {bindable, ILogger, PLATFORM, resolve} from "aurelia";

import {ViewModelBase} from "@application";

import {OutputModel} from "@windows/main/panes/output-pane/output-model";
import {DumpContainer} from "@windows/main/panes/output-pane/components/dump-container";

export abstract class OutputViewBase extends ViewModelBase {
    @bindable public model: OutputModel;
    public dumpContainer?: DumpContainer;
    protected dumpContainerWrapper: Element;

    public constructor() {
        super(resolve(ILogger));
    }

    public attached() {
        this.modelChanged(this.model);
    }

    protected async modelChanged(model: OutputModel | undefined, previous?: OutputModel) {
        if (!model) {
            if (previous) {
                (await this.getDumpContainer(previous)).detachingFromDom();
            }

            this.dumpContainer = undefined;
            this.dumpContainerWrapper.replaceChildren();
            return;
        }

        const dumpContainer = await this.getDumpContainer(model);

        PLATFORM.queueMicrotask(async () => {
            if (previous) {
                (await this.getDumpContainer(previous)).detachingFromDom();
            }

            this.dumpContainer = dumpContainer;
            this.dumpContainerWrapper.replaceChildren(dumpContainer.element);

            dumpContainer.attachedToDom();
        });
    }

    private async getDumpContainer(model: OutputModel) {
        if (this instanceof (await import("@windows/main/panes/output-pane/components/results-view")).ResultsView) {
            return model.resultsDumpContainer;
        } else {
            return model.sqlDumpContainer;
        }
    }
}
