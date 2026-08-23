namespace GreenLand.Application.Common.Interfaces;

/// <summary>Builds absolute links back into the frontend for things the backend emails out (password reset, ...).</summary>
public interface IAppLinkBuilder
{
    string BuildPasswordResetUrl(string token);
}
