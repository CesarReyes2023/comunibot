using Comunibot.Application.Security;

namespace Comunibot.Tests;

internal sealed record TestOperator(string Subject = "test-operator", string Issuer = "test-suite") : ICurrentOperator;
