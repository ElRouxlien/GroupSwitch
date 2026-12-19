using GroupSwitch.Business.Dtos;
using GroupSwitch.Business.Interfaces;
using Microsoft.AspNetCore.SignalR;

namespace GroupSwitch.Api.Hubs
{
    // Envoie les événements. IHubContext permet d'utiliser le Hub depuis l'extérieur du Hub.
    public class SignalRNotificationService : INotificationService
    {
        private readonly IHubContext<RequestsHub> hubContext;
        private readonly ILogger<SignalRNotificationService> logger;

        public SignalRNotificationService(IHubContext<RequestsHub> _hubContext, ILogger<SignalRNotificationService> _logger)
        {
            hubContext = _hubContext;
            logger = _logger;
        }

        // Destinataires : les coordinateurs et l'étudiant concerné, personne d'autre.
        // On n'envoie que des id et le statut : le frontend relit les détails avec l'API, qui vérifie les droits.
        public async Task RequestChanged(ChangeRequestDTO request)
        {
            try
            {
                await hubContext.Clients
                    .Groups(RequestsHub.Coordinators, RequestsHub.StudentGroup(request.StudentId))
                    .SendAsync("RequestChanged", new { requestId = request.Id, studyBlockId = request.StudyBlockId, status = request.Status });
            }
            catch (Exception ex)
            {
                // l'opération est déjà enregistrée : une notification ratée ne doit pas la faire échouer
                logger.LogWarning(ex, "Notification non envoyée pour la demande {RequestId}", request.Id);
            }
        }
    }
}
