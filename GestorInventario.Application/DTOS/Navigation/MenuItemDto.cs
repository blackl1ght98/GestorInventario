namespace GestorInventario.Application.DTOS.Navigation;

public class MenuItemDto
{
    public string Controller { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    public string? Icon { get; set; }
    public string? Title { get; set; }
}