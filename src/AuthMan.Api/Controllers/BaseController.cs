using Microsoft.AspNetCore.Mvc;
using AuthMan.Api.Filters;
using AuthMan.Domain.Interfaces.Utility;
using MediatR;

namespace AuthMan.API.Controllers;

/// <summary>
/// Base controller for all API controllers.
/// Carries [ApiController] behavior and the <see cref="HandleApiExceptionFilter"/>,
/// so every controller returns the standard ApiResponse envelope on errors.
/// Controllers keep their own [Route("api/...")] attributes.
/// </summary>
[ApiController]
[ServiceFilter(typeof(HandleApiExceptionFilter))]
public abstract class BaseController : ControllerBase
{
    private ISender _mediator = null!;
    private ICurrentUserService _currentUser = null!;

    protected ISender Mediator => _mediator ??= HttpContext.RequestServices.GetRequiredService<ISender>();
    
    protected ICurrentUserService CurrentUser => _currentUser ??= HttpContext.RequestServices.GetRequiredService<ICurrentUserService>();
    
    protected string UserId => CurrentUser.UserId;
    // protected Guid TenantId => CurrentUser.TenantId;
}
