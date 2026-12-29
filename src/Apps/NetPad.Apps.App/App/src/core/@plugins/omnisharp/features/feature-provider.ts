import {resolve} from "aurelia";

import {CancellationToken} from "monaco-editor";

import {MonacoEditorUtil} from "@application";
import {IOmniSharpService} from "@plugins/omnisharp";

export abstract class FeatureProvider {
    protected readonly omnisharpService: IOmniSharpService = resolve(IOmniSharpService);

    protected getAbortSignal(cancellationToken: CancellationToken): AbortSignal {
        return MonacoEditorUtil.abortSignalFrom(10000, cancellationToken);
    }
}
