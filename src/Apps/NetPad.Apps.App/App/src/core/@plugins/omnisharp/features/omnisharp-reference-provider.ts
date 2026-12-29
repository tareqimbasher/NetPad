import {CancellationToken, editor, languages, Position} from "monaco-editor";

import {IReferenceProvider} from "@application";
import {FeatureProvider} from "@plugins/omnisharp/features/feature-provider";
import {findUsages} from "@plugins/omnisharp/features/common";

export class OmniSharpReferenceProvider extends FeatureProvider implements IReferenceProvider {
    public async provideReferences(model: editor.ITextModel, position: Position, context: languages.ReferenceContext, token: CancellationToken)
        : Promise<languages.Location[]> {

        return await findUsages(model, this.omnisharpService, position.lineNumber, position.column, true, token) || [];
    }
}
