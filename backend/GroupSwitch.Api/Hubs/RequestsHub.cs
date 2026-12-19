using GroupSwitch.Data.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace GroupSwitch.Api.Hubs
{
    // Hub SignalR : il garde les connexions ouvertes avec les frontends.
    // Il n'a aucune méthode appelable par le client => un utilisateur ne peut pas rejoindre un groupe lui-même.
    [Authorize]
    public class RequestsHub : Hub
    {
        public const string Coordinators = "coordinators";

        public static string StudentGroup(int studentId) => $"student-{studentId}";

        // A la connexion, c'est le serveur qui choisit le groupe SignalR, à partir du token validé
        public override async Task OnConnectedAsync()
        {
            if (Context.User!.IsInRole(Roles.Coordinator))
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, Coordinators);
            }
            else
            {
                var studentId = int.Parse(Context.User.Claims.First(c => c.Type == "StudentId").Value);
                await Groups.AddToGroupAsync(Context.ConnectionId, StudentGroup(studentId));
            }

            await base.OnConnectedAsync();
        }
    }
}
