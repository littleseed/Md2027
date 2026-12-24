using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Md2027.Data.Entities;

[Table("Persone")]
public class Persona
{
    [Key]
    public int Id { get; set; }

    [Required]
    [MaxLength(250)]
    public string Cognome { get; set; } = "";

    [Required]
    [MaxLength(250)]
    public string Nome { get; set; } = "";

    [Required]
    public DateTime DataNascita { get; set; }

    [Required]
    [MaxLength(20)]
    public string CodiceFiscale { get; set; } = "";

    public int? IdComuneResidenza { get; set; }

    public ICollection<Tessera> Tessere { get; set; } = new List<Tessera>();
}
