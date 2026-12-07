
using System.Threading;
using System.Threading.Tasks;

using SIMS.Application.Authorization;

namespace SIMS.Application.Interfaces.Services;

/// <summary>
/// Provides the authorization context of the
/// currently authenticated SIMS user.
///
/// This interface belongs to the Application
/// layer and has no dependency on ASP.NET Core.
/// </summary>
public interface IGradeAuthorizationContextProvider
{
    // ==========================================
    // 1. GET CURRENT AUTHORIZATION CONTEXT
    // ==========================================

    /// <summary>
    /// Gets the current user's authorization
    /// context from trusted authentication
    /// and RBAC sources.
    ///
    /// Anonymous or invalid identities must
    /// receive a denied context.
    /// </summary>
    Task<GradeAuthorizationContext> GetCurrentAsync(
        CancellationToken cancellationToken = default);
}
