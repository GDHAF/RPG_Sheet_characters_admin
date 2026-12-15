using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;

namespace RPG_Sheet_characters_admin.Models;

public partial class ScareContext : DbContext
{
    public ScareContext()
    {
    }

    public ScareContext(DbContextOptions<ScareContext> options)
        : base(options)
    {
    }

    public virtual DbSet<UsuarioModel> Usuarios { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<UsuarioModel>(entity =>
        {
            entity.HasKey(e => e.Usuario).HasName("usuario_pkey");

            entity.ToTable("usuario");

            entity.Property(e => e.Usuario)
                .HasMaxLength(50)
                .HasColumnName("usuario");

            entity.Property(e => e.Email)
                .HasMaxLength(50)
                .IsRequired(false)
                .HasColumnName("email");

            entity.Property(e => e.Senha)
                .HasMaxLength(255)
                .IsRequired(false)
                .HasColumnName("senha");

            entity.Property(e => e.Tipo)
                .HasMaxLength(10)
                .IsRequired(false)
                .HasColumnName("tipo");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}