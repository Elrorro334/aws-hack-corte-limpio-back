using System.Diagnostics.CodeAnalysis;

[assembly: SuppressMessage(
    "Naming",
    "CA1716:Identifiers should not match keywords",
    Scope = "type",
    Target = "~T:CorteLimpio.Domain.Comun.Error",
    Justification = "El nombre Error viene del plan de la spec 001 y la solución solo se consume desde C#.")]
