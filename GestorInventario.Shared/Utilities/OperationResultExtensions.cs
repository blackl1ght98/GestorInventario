namespace GestorInventario.Shared.Utilities;

public static class OperationResultExtensions
{
    /// <summary>Propaga un fallo conservando su mensaje y su código de error.</summary>
    private static OperationResult<TOut> PropagarFallo<TOut>(string message, string? errorCode)
        => OperationResult<TOut>.Fail(message) with { ErrorCode = errorCode };

    // ESTE es el que te permite hacer: await _service.MetodoAsync().BindAsync(...)
    public static async Task<OperationResult<TOut>> BindAsync<T, TOut>(
        this Task<OperationResult<T>> task,
        Func<T, Task<OperationResult<TOut>>> next)
    {
        var result = await task;
        if (!result.Success) return PropagarFallo<TOut>(result.Message, result.ErrorCode);
        if (!result.HasData)
            return OperationResult<TOut>.Fail("El resultado no contiene datos para continuar.");
        return await next(result.Data!);
    }

    // ESTE es el que te permite hacer: await _service.MetodoAsync().Bind(...)
    public static async Task<OperationResult<TOut>> Bind<T, TOut>(
        this Task<OperationResult<T>> task,
        Func<T, OperationResult<TOut>> next)
    {
        var result = await task;
        if (!result.Success) return PropagarFallo<TOut>(result.Message, result.ErrorCode);
        if (!result.HasData)
            return OperationResult<TOut>.Fail("El resultado no contiene datos para continuar.");
        return next(result.Data!);
    }

    /// <summary>
    /// Pasa el OperationResult completo (éxito o fallo) a <paramref name="next"/>,
    /// para que la rama de error también pueda resolverse dentro de la cadena.
    /// </summary>
    public static async Task<OperationResult<TOut>> BindResultAsync<T, TOut>(
        this Task<OperationResult<T>> task,
        Func<OperationResult<T>, Task<OperationResult<TOut>>> next) =>
        await next(await task);
    
        
 

}
