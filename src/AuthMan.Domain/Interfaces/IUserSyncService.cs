using System.Security.Claims;
using AuthMan.Domain.Entities;

namespace AuthMan.Domain.Interfaces;

public interface IUserSyncService
{
    Task<ApplicationUser> SyncAsync(ClaimsPrincipal principal);
}
