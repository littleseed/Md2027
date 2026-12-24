using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Md2027.Data.Entities;

[Table("Discipline")]
public class Disciplina
{
    [Key]
    public int Id { get; set; }

    public int IdAttivita { get; set; }

    [Required]
    [MaxLength(10)]
    public string Codice { get; set; } = "";

    [Required]
    [MaxLength(100)]
    public string Descrizione { get; set; } = "";

    public ICollection<Tessera> Tessere { get; set; } = new List<Tessera>();
}
