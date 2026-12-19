using GroupSwitch.Business.Dtos;

namespace GroupSwitch.Business.Interfaces
{
    // Prévenir les utilisateurs connectés. La couche Business ne connaît pas SignalR :
    // l'implémentation est dans l'Api (SignalRNotificationService)
    public interface INotificationService
    {
        public Task RequestChanged(ChangeRequestDTO request);
    }
}
