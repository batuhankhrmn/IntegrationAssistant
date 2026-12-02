namespace IntegrationAssistant.Application.Services;

public interface ICompanyCacheInvalidator
{
    Task InvalidateAsync(CancellationToken cancellationToken = default);
}
