using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Md2027.Data.Entities;

namespace Md2027.Data
{
    public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : IdentityDbContext<ApplicationUser>(options)
    {
        public DbSet<Stagione> Stagioni => Set<Stagione>();
        public DbSet<Disciplina> Discipline => Set<Disciplina>();
        public DbSet<Persona> Persone => Set<Persona>();
        public DbSet<Societa> Societa => Set<Societa>();
        public DbSet<Tessera> Tessere => Set<Tessera>();
        public DbSet<TesseratoPerSquadra> TesseratiPerSquadra => Set<TesseratoPerSquadra>();

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            builder.Entity<Disciplina>()
                .HasIndex(d => d.Codice)
                .IsUnique();

            builder.Entity<Persona>()
                .HasIndex(p => p.CodiceFiscale)
                .IsUnique();

            builder.Entity<Persona>()
                .HasIndex(p => new { p.Cognome, p.Nome });

            builder.Entity<Societa>()
                .HasIndex(s => new { s.Codice, s.SocietaId })
                .IsUnique();

            builder.Entity<Societa>()
                .HasIndex(s => s.IdComitato);

            builder.Entity<Tessera>()
                .HasIndex(t => t.NumeroTessera)
                .IsUnique();

            builder.Entity<Tessera>()
                .HasIndex(t => t.IdPersona);

            builder.Entity<Tessera>()
                .HasIndex(t => t.IdSocieta);

            builder.Entity<Tessera>()
                .HasIndex(t => t.IdStagione);

            builder.Entity<TesseratoPerSquadra>()
                .HasKey(t => new { t.IdStagione, t.IdSquadra, t.IdTessera });

            builder.Entity<TesseratoPerSquadra>()
                .HasIndex(t => t.IdSquadra);
        }
    }
}

