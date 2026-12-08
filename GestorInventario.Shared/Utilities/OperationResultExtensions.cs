namespace GestorInventario.Shared.Utilities;

public static class OperationResultExtensions
{
    // ESTE es el que te permite hacer: await _service.MetodoAsync().BindAsync(...)
    public static async Task<OperationResult<TOut>> BindAsync<T, TOut>(
        this Task<OperationResult<T>> task,
        Func<T, Task<OperationResult<TOut>>> next)
    {
        var result = await task;
        if (!result.Success) return OperationResult<TOut>.Fail(result.Message);
        return await next(result.Data!);
    }

    // ESTE es el que te permite hacer: await _service.MetodoAsync().Bind(...)
    public static async Task<OperationResult<TOut>> Bind<T, TOut>(
        this Task<OperationResult<T>> task,
        Func<T, OperationResult<TOut>> next)
    {
        var result = await task;
        if (!result.Success) return OperationResult<TOut>.Fail(result.Message);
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

    /// <summary>Igual que BindResultAsync pero con <paramref name="next"/> síncrono.</summary>
    public static async Task<OperationResult<TOut>> BindResult<T, TOut>(
        this Task<OperationResult<T>> task,
        Func<OperationResult<T>, OperationResult<TOut>> next) =>
        next(await task);

}
