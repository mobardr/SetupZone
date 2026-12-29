using System.ComponentModel.DataAnnotations;

namespace SetupZone.Models;

public class Category
{
    public int Id { get; set; }

    [Required, StringLength(80)]
    public string Name { get; set; } = string.Empty;

    public List<Product> Products { get; set; } = [];
}
