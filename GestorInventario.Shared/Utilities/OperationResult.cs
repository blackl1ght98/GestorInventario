namespace GestorInventario.Shared.Utilities
{
    /// <summary>
    /// Clase central de resultados de operación. 
    ///
    /// ⚠️ ADVERTENCIA: No modificar la estructura de esta clase sin revisar TODAS las referencias.
    /// Cambios en los constructores, propiedades o métodos estáticos pueden romper
    /// múltiples capas de la aplicación simultáneamente.
    ///
    /// El constructor sin parámetros es necesario para que PolicyHandler pueda
    /// crear instancias mediante Activator.CreateInstance en la acción de fallback.
    /// No eliminar aunque parezca innecesario.
    ///
    /// Si necesitas añadir funcionalidad, hazlo de forma aditiva (nuevos métodos)
    /// sin modificar los existentes.
    /// </summary>
    /// <typeparam name="T">Tipo de dato que contiene el resultado de la operación.</typeparam>
    public record OperationResult<T>
    {
        /// <summary> Indica si la operación se completó exitosamente. </summary>
        public bool Success { get; init; }

        /// <summary> Mensaje de confirmación o de error. </summary>
        public string Message { get; init; }

        /// <summary> Dato devuelto por la operación, si lo hay. </summary>
        public T? Data { get; init; }

        /// <summary>
        /// Código de error opcional para distinguir fallos sin depender del texto del mensaje.
        /// </summary>
        public string? ErrorCode { get; init; }

        /// <summary>
        /// Indica si el resultado se construyó con un dato. Es necesario porque
        /// Data == null no detecta un Ok() vacío cuando T es un tipo valor
        /// (int, bool, tuplas): en ese caso Data vale default(T) y nunca es null.
        /// </summary>
        private readonly bool _hasData;

        // Constructor privado: todos los resultados se crean por Ok/Fail, de modo que
        // Success, Data y _hasData no pueden contradecirse desde fuera de la clase.
        private OperationResult(bool success, string message, T? data, bool hasData)
        {
            Success = success;
            Message = message;
            Data = data;
            _hasData = hasData;
        }

        /// <summary> Constructor sin parámetros requerido por PolicyHandler (Activator.CreateInstance). </summary>
        public OperationResult() : this(false, string.Empty, default, false) { }

        /// <summary> Indica si la operación se completó exitosamente. </summary>
        public bool IsSuccess => Success;

        /// <summary> Indica si la operación falló. </summary>
        public bool IsFailure => !Success;

        /// <summary> Verifica si la operación produjo un dato (válido también para tipos valor). </summary>
        public bool HasData => _hasData;

        #region Métodos de Creación Exitosa (Ok)

        /// <summary> Crea un resultado exitoso con un mensaje personalizado y datos opcionales. </summary>
        public static OperationResult<T> Ok(T? data, string message)
            => new(true, message, data, data is not null);

        /// <summary>
        /// Crea un resultado exitoso centrado en la devolución de datos.
        /// Si T es string, "Ok(texto)" puede resolverse a Ok(string message) y dejar
        /// Data nulo: usa siempre el argumento nombrado Ok(data: texto).
        /// </summary>
        public static OperationResult<T> Ok(T? data = default)
            => new(true, "Operación exitosa", data, data is not null);

        /// <summary>
        /// Crea un resultado exitoso devolviendo solo un mensaje de confirmación (Data queda nulo).
        /// ⚠️ Con T = string esta sobrecarga gana a Ok(T? data): usa Ok(data: ...) si el
        /// texto es el dato y no el mensaje.
        /// </summary>
        public static OperationResult<T> Ok(string message)
            => new(true, message, default, false);

        /// <summary> Crea un resultado exitoso genérico sin datos adicionales. </summary>
        public static OperationResult<T> Ok()
            => new(true, "Operación exitosa", default, false);

        #endregion

        #region Métodos de Creación Fallida (Fail)

        /// <summary> Crea un resultado fallido con un mensaje de error específico. </summary>
        public static OperationResult<T> Fail(string message)
            => new(false, message, default, false);

        /// <summary> Crea un resultado fallido con un mensaje de error genérico. </summary>
        public static OperationResult<T> Fail()
            => new(false, "Operación fallida", default, false);

        #endregion

        /// <summary>
        /// Extrae el valor de <see cref="Data"/> asegurando que la operación fue exitosa y que el dato no es nulo.
        /// </summary>
        /// <returns>El valor de tipo <typeparamref name="T"/> contenido en Data.</returns>
        /// <exception cref="InvalidOperationException">Se lanza si <see cref="Success"/> es falso o si <see cref="HasData"/> es falso.</exception>
        /// <remarks>
        /// Use este método cuando esté seguro de que el flujo de negocio garantiza la existencia de Data
        /// si la operación fue exitosa. Evita comprobaciones manuales de nulos repetitivas.
        /// </remarks>
        public T Unwrap()
        {
            // Se distinguen los dos casos: un fallo propagado no es lo mismo que un
            // Ok sin datos (antes ambos decían "fallido o vacío: Operación exitosa").
            if (!Success)
                throw new InvalidOperationException(
                    $"No se puede acceder a Data: la operación falló. {Message}");

            if (!_hasData)
                throw new InvalidOperationException(
                    "No se puede acceder a Data: la operación fue exitosa pero no devolvió datos.");

            return Data!;
        }


     
     
        

    }
}