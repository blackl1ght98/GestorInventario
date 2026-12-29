namespace GestorInventario.Application.Interfaces.Authentication;

/// <summary>
/// Resultado de evaluar el bloqueo por fuerza bruta sobre un email.
/// </summary>
/// <param name="Bloqueado">True si el email está bloqueado por acumulación de fallos.</param>
/// <param name="MinutosRestantes">Minutos enteros (>= 1) que faltan para desbloquear; 0 si no está bloqueado.</param>
public record BloqueoAcceso(bool Bloqueado, int MinutosRestantes);
