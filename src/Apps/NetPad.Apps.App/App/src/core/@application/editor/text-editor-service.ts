import {ITextEditor} from "@application/editor/text-editor";
import {ITextEditorService} from "@application/editor/itext-editor-service";

export class TextEditorService implements ITextEditorService {
    public active: ITextEditor | undefined;
}
