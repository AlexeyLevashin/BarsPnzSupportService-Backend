namespace Application.Dto.Users.Requests;

public class UpdateNotificationSettingsRequest
{
    public bool RequestReplies { get; set; } = true;
    public bool RequestStatusChanges { get; set; } = true;
}
