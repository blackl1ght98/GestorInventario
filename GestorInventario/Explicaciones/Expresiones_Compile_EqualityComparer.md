# Expresiones, Compile y EqualityComparer en C#

En C# existen tres conceptos que suelen generar confusión al trabajar con consultas y código genérico: **Expression<T>**, **`.Compile()`** y **`EqualityComparer<T>.Default`**. Este documento los explica de forma clara y con ejemplos prácticos.

---

## 1. Expression<T>: La "receta", no el plato

### ¿Qué es?

Una expresión (`Expression<T>`) es una **representación en árbol de una operación**, no el código ejecutable en sí. Es decir, no es el código que se ejecuta directamente, sino una descripción de **qué se quiere hacer**.

### Analogía

Imagina la diferencia entre:
- **Una receta de cocina**: "Hervir agua, añadir sal, cocinar 10 minutos"
- **El plato ya cocinado**: La comida lista en el plato

| | `Func<T, TResult>` | `Expression<Func<T, TResult>>` |
|---|---|---|
| **Qué es** | El código ya listo para ejecutar | La "receta" o estructura del código |
| **Cuándo se ejecuta** | Inmediatamente al llamarlo | Nunca se ejecuta solo; alguien más debe interpretarlo |
| **Uso típico** | Lógica normal de C# | Consultas a bases de datos (Entity Framework) |

### Ejemplo práctico

```csharp
// Esto es una función normal (ya lista para usar)
Func<int, int> duplicar = x => x * 2;
int resultado = duplicar(5); // Resultado: 10

// Esto es una expresión (la "receta", aún no ejecutada)
Expression<Func<int, int>> expr = x => x * 2;

// ❌ Esto NO compila:
// int resultado = expr(5); // Error de compilación

// Para ejecutarla, primero hay que "compilarla":
Func<int, int> func = expr.Compile();
int resultado = func(5); // Resultado: 10
```

**¿Para qué sirve `Expression<T>`?**

Principalmente para que herramientas como **Entity Framework** puedan leer tu código y convertirlo a SQL. Por ejemplo:

```csharp
// Esta es una expresión, no código ejecutado directamente
Expression<Func<Producto, bool>> filtro = p => p.Precio > 100;

// Entity Framework lee esa "receta", la traduce a SQL y envía a la base de datos:
// SELECT * FROM Productos WHERE Precio > 100
var resultado = contexto.Productos.Where(filtro).ToList();
```

Si usaras `Func<Producto, bool>` en lugar de `Expression<Func<Producto, bool>>`, Entity Framework no podría leer la lógica interna; tendría que traer **todos los productos a memoria** para filtrarlos en C#, lo cual es lentísimo.

---

## 2. `.Compile()`: Convertir la "receta" en plato listo

`Compile()` toma una expresión (`Expression<T>`) y la convierte en un delegado ejecutable (`Func<T, TResult>`).

### ¿Por qué es necesario?

Porque una expresión no se puede ejecutar directamente. Primero debe "compilarse" a código que el motor de .NET pueda correr.

```csharp
Expression<Func<int, int>> expr = x => x * 2;

// ❌ Esto NO compila:
// int resultado = expr(5); // Error de compilación

// ✅ Primero hay que "compilar" la expresión:
Func<int, int> func = expr.Compile();
int resultado = func(5); // Resultado: 10
```

### ¿Cuándo usarlo?

Solo cuando necesitas **ejecutar** una expresión que está guardada como árbol de sintaxis. En la mayoría de los casos normales de C#, usas `Func<T, TResult>` directamente y no necesitas `.Compile()`.

---

## 3. `EqualityComparer<T>.Default`: Comparar valores de forma genérica

### El problema

Cuando escribes código genérico (que funciona con cualquier tipo `T`), no puedes usar el operador `==` directamente porque C# no sabe si ese tipo `T` soporta el operador `==`:

```csharp
// ❌ Esto NO compila:
// bool SonIguales<T>(T a, T b) => a == b;  // Error: no se puede usar '==' con tipo genérico T
```

### La solución: `EqualityComparer<T>.Default`

Es una forma **segura y genérica** de comparar dos valores del mismo tipo sin conocer su tipo específico de antemano.

```csharp
bool SonIguales<T>(T a, T b) =>
    EqualityComparer<T>.Default.Equals(a, b);
```

**¿Cómo funciona internamente?**
- Si el tipo `T` implementa `IEquatable<T>`, usa su método `Equals`.
- Si no, usa `object.Equals`.

### Ejemplo práctico

```csharp
// Esto funciona:
var a = 5;
var b = 5;
bool mismo = EqualityComparer<int>.Default.Equals(a, b); // true

// Esto también funciona con tipos personalizados:
var p1 = new Persona { Id = 1 };
var p2 = new Persona { Id = 1 };
// Si Persona implementa IEquatable<Persona>, compara por el valor de Id.
// Si no, compara por referencia (¿son el mismo objeto en memoria?).
```

**¿Por qué no usar `==` directamente en genéricos?**

Porque C# no sabe en tiempo de compilación si el tipo `T` soporta el operador `==`. `EqualityComparer<T>.Default` resuelve ese problema de forma segura.

---

## Ejemplo completo: todo junto

Imagina que tienes una clase de producto y quieres crear una lista de opciones para un desplegable:

```csharp
public class Producto
{
    public int Id { get; set; }
    public string Nombre { get; set; } = "";
    public decimal Precio { get; set; }
}

// Ejemplo de uso:
var productos = new List<Producto>
{
    new() { Id = 1, Nombre = "Laptop", Precio = 1000 },
    new() { Id = 2, Nombre = "Mouse", Precio = 25 },
    new() { Id = 3, Nombre = "Teclado", Precio = 50 }
};

var seleccionado = 2;

// Con el método genérico:
var opciones = productos.Select(p => new SelectListItem
{
    Value = p.Id.ToString(),      // Expresión que extrae el valor
    Text = p.Nombre,              // Expresión que extrae el texto
    Selected = p.Id == 2          // Comparación por valor, no por referencia
    // ↑ Aquí usamos EqualityComparer<int>.Default implícitamente
}).ToList();
```

### ¿Qué ocurre internamente en el mapeo?

1. `expression.Compile()` convierte la expresión `p => p.Id` en una función ejecutable.
2. `EqualityComparer<int>.Default.Equals(compiledValue(item), selectedValue)` compara los `Id` correctamente (**por valor, no por referencia**).
3. Se genera la lista de opciones para el desplegable HTML.

---

## Tabla resumen

| Concepto | ¿Qué hace? | Cuándo usarlo |
|----------|------------|---------------|
| **`Expression<T>`** | Representa una expresión como datos (árbol de sintaxis), no como código ejecutable | Cuando necesitas inspeccionar o traducir la lógica (por ejemplo, en Entity Framework para convertir a SQL) |
| **`.Compile()`** | Convierte una expresión en un delegado ejecutable | Cuando necesitas ejecutar una expresión como código normal |
| **`EqualityComparer<T>.Default`** | Compara dos valores de forma segura y genérica | Cuando comparas valores dentro de métodos genéricos sin saber el tipo exacto de antemano |

---

### Recomendación final

- **No uses `object` como tipo de retorno en expresiones lambda** si sabes qué tipo va a devolver. Usa tipos genéricos explícitos (`TValue`) para evitar hacer `ToString()` a ciegas y comparar por texto en lugar de por valor real.
- **Usa `Expression<T>` solo cuando realmente necesites inspeccionar o traducir la lógica** (por ejemplo, para construir consultas a bases de datos).
- **Usa `EqualityComparer<T>.Default`** cuando escribas código genérico y necesites comparar valores de forma segura sin saber el tipo concreto de antemano.