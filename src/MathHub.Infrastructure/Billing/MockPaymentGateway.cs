using MathHub.Modules.Billing.Application;
using MathHub.SharedKernel.Application;
using Microsoft.Extensions.Hosting;
namespace MathHub.Infrastructure.Billing;
public sealed class MockPaymentGateway(IHostEnvironment environment) : IPaymentGateway
{
    public Task<GatewayResult> ChargeAsync(Guid requestId, decimal amount, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (!environment.IsDevelopment()) throw new RequestRejectedException(ErrorKind.Forbidden, "payment.test-only", "Тестова оплата недоступна в цьому середовищі.");
        return Task.FromResult(new GatewayResult($"mock-{requestId:N}", amount > 0));
    }
}
