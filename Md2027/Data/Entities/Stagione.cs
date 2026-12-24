using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Md2027.Data.Entities;

[Table("Stagioni")]
public class Stagione
{
    [Key]
    public int Id { get; set; }

    [Required]
    [MaxLength(50)]
    [Column("Stagione")]
    public string Descrizione { get; set; } = "";

    public ICollection<Tessera> Tessere { get; set; } = new List<Tessera>();
}
