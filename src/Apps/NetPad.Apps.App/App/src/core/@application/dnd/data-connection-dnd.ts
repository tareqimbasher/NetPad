import {DndType} from "@application/dnd/dnd-type";
import {DragAndDropBase} from "@application/dnd/drag-and-drop-base";

/**
 * Represents a drag-and-dropped DataConnection.
 */
export class DataConnectionDnd extends DragAndDropBase {
    constructor(public readonly dataConnectionId: string) {
        super(DndType.DataConnection);
    }
}
