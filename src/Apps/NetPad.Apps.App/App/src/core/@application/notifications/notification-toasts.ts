import {INotificationService} from "@application/notifications/inotification-service";
import {INotification} from "@application/notifications/inotification";
import {severityIcon, severityTextClass} from "@application/notifications/notification-appearance";

/**
 * Renders active toasts. Backed by {@link INotificationService}.
 */
export class NotificationToasts {
    public readonly icon = severityIcon;
    public readonly textClass = severityTextClass;

    constructor(@INotificationService readonly notificationService: INotificationService) {
    }

    public dismiss(notification: INotification) {
        this.notificationService.dismissToast(notification);
    }
}
