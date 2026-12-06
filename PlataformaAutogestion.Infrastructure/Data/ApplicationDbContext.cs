using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;
using PlataformaAutogestion.Domain.Entities;
using static PlataformaAutogestion.Domain.Enums.QuestionState;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Claims;

namespace PlataformaAutogestion.Infrastructure.Data
{
    public class ApplicationDbContext : DbContext
    {
        private readonly bool isTestingEnvironment;
        // Permite obtener información de la request actual, como usuario logueado y claims.
        private readonly IHttpContextAccessor _httpContextAccessor;

        public ApplicationDbContext(
            DbContextOptions<ApplicationDbContext> options,
            // Acceso al HttpContext para leer datos del usuario autenticado.
            IHttpContextAccessor httpContextAccessor,
            bool isTestingEnvironment = false) : base(options)
        {
            _httpContextAccessor = httpContextAccessor;
            this.isTestingEnvironment = isTestingEnvironment;
        }

        //Tablas
        public DbSet<Company> Companys { get; set; }
        public DbSet<User> Users { get; set; }
        public DbSet<Workday> Workdays { get; set; }
        public DbSet<Liquidation> Liquidations { get; set; }
        public DbSet<DetailLiquidation> Details { get; set; }
        public DbSet<PasswordResetToken> PasswordResetTokens { get; set; }
        public DbSet<Notification> Notifications { get; set; }
        public DbSet<RateHistory> RateHistories { get; set; }
        public DbSet<Cargo> Cargos { get; set; }
        public DbSet<ConceptoLiquidacion> Conceptos { get; set; }
        public DbSet<ReciboLinea> ReciboLineas { get; set; }
        public DbSet<Licencia> Licencias { get; set; }

        // Método para extraer el IdCompany del token JWT.
        private int? GetCurrentCompanyId()
        {
            var claim = _httpContextAccessor.HttpContext?.User?.FindFirst("IdCompany")?.Value;
            // Convierte el claim a int; si no existe o no es válido, devuelve 0.
            return int.TryParse(claim, out var id) ? id : 0;
        }

        // Método para obtener el rol del usuario desde el token JWT.
        private string? GetCurrentRole()
        {
            return _httpContextAccessor.HttpContext?.User?.FindFirst(ClaimTypes.Role)?.Value;
        }

        //Entidades a tablas
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            //filtros
            modelBuilder.Entity<User>().HasQueryFilter(u => GetCurrentRole() == "SuperAdmin" || u.IdCompany == GetCurrentCompanyId());
            // Filtra jornadas por la empresa del usuario logueado.
            modelBuilder.Entity<Workday>().HasQueryFilter(w => w.IdCompany == GetCurrentCompanyId());
            // Filtra liquidaciones por la empresa del usuario logueado.
            modelBuilder.Entity<Liquidation>().HasQueryFilter(l => l.IdCompany == GetCurrentCompanyId());
            // Filtra detalles de liquidación por la empresa del usuario logueado.
            modelBuilder.Entity<DetailLiquidation>().HasQueryFilter(dl => dl.IdCompany == GetCurrentCompanyId());
            // Filtra los avisos por la empresa del usuario logueado.
            modelBuilder.Entity<Notification>().HasQueryFilter(n => n.IdCompany == GetCurrentCompanyId());
            // Filtra el historial de valores hora por la empresa del usuario logueado.
            modelBuilder.Entity<RateHistory>().HasQueryFilter(r => r.IdCompany == GetCurrentCompanyId());

            // Filtra los cargos por la empresa del usuario logueado.
            modelBuilder.Entity<Cargo>().HasQueryFilter(c => c.IdCompany == GetCurrentCompanyId());

            // Filtra los conceptos de liquidación por la empresa del usuario logueado.
            modelBuilder.Entity<ConceptoLiquidacion>().HasQueryFilter(c => c.IdCompany == GetCurrentCompanyId());

            // Filtra las licencias por la empresa del usuario logueado.
            modelBuilder.Entity<Licencia>().HasQueryFilter(l => l.IdCompany == GetCurrentCompanyId());

            //// Configuración de las entidades.
            modelBuilder.Entity<Company>(entity =>
            {
                entity.ToTable("Companys");
                entity.HasKey(c => c.Id);
                entity.Property(c => c.Name).IsRequired().HasMaxLength(150);
                entity.Property(c => c.Cuit).IsRequired();
                entity.Property(c => c.DateHigh).IsRequired();
                entity.Property(c => c.IsActive).IsRequired().HasDefaultValue(true);
                entity.Property(c => c.HistoryAccessEnabled).IsRequired().HasDefaultValue(false);
                entity.Property(c => c.ParameterSystem).IsRequired();
                entity.Property(c => c.HorasOrdinariasDia).IsRequired().HasDefaultValue(8m);
                entity.Property(c => c.Domicilio).HasMaxLength(200);
                entity.Property(c => c.ActividadPrincipal).HasMaxLength(150);
                entity.Property(c => c.ConvenioColectivo).HasMaxLength(150);
                entity.Property(c => c.TipoEmpleador).HasMaxLength(100);
                entity.Property(c => c.LugarDePago).HasMaxLength(200);
                entity.Property(c => c.DailyHoursLimit).IsRequired().HasDefaultValue(12m);
                entity.Property(c => c.FichajeSecret).HasMaxLength(200);
            });

            modelBuilder.Entity<Cargo>(entity =>
            {
                entity.ToTable("Cargos");
                entity.HasKey(c => c.Id);
                entity.Property(c => c.Nombre).IsRequired().HasMaxLength(100);
                entity.Property(c => c.Categoria).HasMaxLength(100);
                entity.Property(c => c.ValorHora).IsRequired();
                entity.Property(c => c.IsActive).IsRequired().HasDefaultValue(true);

                entity.HasIndex(c => c.IdCompany);

                entity.HasOne(c => c.Company)
                    .WithMany(co => co.cargos)
                    .HasForeignKey(c => c.IdCompany);
            });

            modelBuilder.Entity<ConceptoLiquidacion>(entity =>
            {
                entity.ToTable("Conceptos");
                entity.HasKey(c => c.Id);
                entity.Property(c => c.Descripcion).IsRequired().HasMaxLength(150);
                entity.Property(c => c.IsActive).IsRequired().HasDefaultValue(true);

                // El código no se repite dentro de la empresa.
                entity.HasIndex(c => new { c.IdCompany, c.Codigo }).IsUnique();

                entity.HasOne(c => c.Company)
                    .WithMany()
                    .HasForeignKey(c => c.IdCompany);
            });

            modelBuilder.Entity<Licencia>(entity =>
            {
                entity.ToTable("Licencias");
                entity.HasKey(l => l.Id);
                entity.Property(l => l.Motivo).HasMaxLength(250);
                entity.Property(l => l.MotivoRechazo).HasMaxLength(250);

                entity.HasIndex(l => new { l.IdCompany, l.Estado });
                entity.HasIndex(l => new { l.IdUser, l.Desde });

                entity.HasOne(l => l.Company)
                    .WithMany()
                    .HasForeignKey(l => l.IdCompany);

                entity.HasOne(l => l.Usuario)
                    .WithMany()
                    .HasForeignKey(l => l.IdUser);
            });

            modelBuilder.Entity<ReciboLinea>(entity =>
            {
                entity.ToTable("ReciboLineas");
                entity.HasKey(l => l.Id);
                entity.Property(l => l.Descripcion).IsRequired().HasMaxLength(150);

                entity.HasIndex(l => l.IdDetailLiquidation);

                entity.HasOne<DetailLiquidation>()
                    .WithMany(d => d.Lineas)
                    .HasForeignKey(l => l.IdDetailLiquidation);
            });

            modelBuilder.Entity<RateHistory>(entity =>
            {
                entity.ToTable("RateHistories");
                entity.HasKey(r => r.Id);
                entity.Property(r => r.RateType).IsRequired().HasMaxLength(20);
                entity.Property(r => r.ChangedAt).IsRequired();
                entity.Property(r => r.UserName).HasMaxLength(100);

                entity.HasIndex(r => new { r.IdCompany, r.ChangedAt });

                entity.HasOne(r => r.Company)
                    .WithMany()
                    .HasForeignKey(r => r.IdCompany);

                entity.HasOne(r => r.Cargo)
                    .WithMany()
                    .HasForeignKey(r => r.IdCargo)
                    .IsRequired(false);
            });

            modelBuilder.Entity<Notification>(entity =>
            {
                entity.ToTable("Notifications");
                entity.HasKey(n => n.Id);
                entity.Property(n => n.Type).IsRequired().HasMaxLength(30);
                entity.Property(n => n.Message).IsRequired().HasMaxLength(250);
                entity.Property(n => n.IdWorkday).HasMaxLength(50);
                entity.Property(n => n.CreatedAt).IsRequired();

                entity.HasIndex(n => new { n.IdCompany, n.IsRead, n.CreatedAt });

                entity.HasOne(n => n.Company)
                    .WithMany()
                    .HasForeignKey(n => n.IdCompany);
            });

            
            modelBuilder.Entity<User>(entity =>
            {
                entity.ToTable("Users");
                entity.HasKey(u => u.Id);
                entity.Property(u => u.Name).IsRequired().HasMaxLength(100);
                entity.Property(u => u.Email).IsRequired().HasMaxLength(150);
                entity.Property(u => u.UserName).IsRequired().HasMaxLength(50);
                entity.Property(u => u.Password).IsRequired().HasMaxLength(255);
                entity.Property(u => u.CreationDate).IsRequired();
                entity.Property(u => u.role).IsRequired();
                entity.Property(u => u.Legajo).HasMaxLength(30);
                entity.Property(u => u.ObraSocial).HasMaxLength(100);
                entity.Property(u => u.Modalidad).IsRequired().HasDefaultValue(Modalidades.Jornalizado);

                // Un CUIL no se repite dentro de la misma empresa (los nulos no cuentan).
                entity.HasIndex(u => new { u.IdCompany, u.Cuil }).IsUnique();

                // Relaciónes
                entity.HasOne(u => u.Cargo)
                    .WithMany(c => c.users)
                    .HasForeignKey(u => u.IdCargo)
                    .IsRequired(false);

                entity.HasOne(u => u.Company)
                    .WithMany(c => c.users)
                    .HasForeignKey(u => u.IdCompany)
                    .IsRequired(false);
            });


            modelBuilder.Entity<Workday>(entity =>
            {
                entity.ToTable("Workdays");
                entity.HasKey(w => w.Id);
                entity.Property(w => w.Id).HasMaxLength(50);
                entity.Property(w => w.HoursWorked).IsRequired();
                entity.Property(w => w.DateEntry).IsRequired();
                entity.Property(w => w.DateApproval).IsRequired(false);
                entity.Property(w => w.MotivoRechazo).HasMaxLength(250);
                entity.Property(w => w.Estado).IsRequired();
                entity.Property(w => w.ValorHoraAplicado).IsRequired().HasDefaultValue(0m);
                entity.Property(w => w.EsFeriado).IsRequired().HasDefaultValue(false);
                entity.Property(w => w.Origen).IsRequired().HasDefaultValue(OrigenJornada.Manual);
                entity.Property(w => w.MotivoCorreccion).HasMaxLength(250);

                // Relaciónes
                entity.HasOne(w => w.Company)
                    .WithMany(c => c.workdays)
                    .HasForeignKey(w => w.IdCompany);

                // Relación con usuario.
                entity.HasOne(w => w.Usuario)
                    .WithMany(u => u.workdays)
                    .HasForeignKey(w => w.IdUser);
            });

            modelBuilder.Entity<Liquidation>(entity =>
            {
                entity.ToTable("Liquidations");
                entity.HasKey(l => l.Id);
                entity.Property(l => l.LiquidationDate).IsRequired();
                entity.Property(l => l.Total).IsRequired();
                entity.Property(l => l.Tipo).IsRequired().HasDefaultValue(PlataformaAutogestion.Domain.Enums.TipoLiquidacion.Mensual);

                // Relaciónes
                entity.HasOne(l => l.Company)
                    .WithMany(c => c.liquidations)
                    .HasForeignKey(l => l.IdCompany);
            });

            modelBuilder.Entity<DetailLiquidation>(entity =>
            {
                entity.ToTable("Details");
                entity.HasKey(dl => dl.Id);
                entity.Property(dl => dl.TotalHours).IsRequired();
                entity.Property(dl => dl.Amount).IsRequired();
                entity.Property(dl => dl.Periodo).HasMaxLength(7);

                // Relaciónes
                entity.HasOne(dl => dl.Liquidation)
                    .WithMany(l => l.detailLiquidations)
                    .HasForeignKey(dl => dl.IdLiquidation);

                entity.HasOne(dl => dl.Company)
                    .WithMany(c => c.detailLiquidations)
                    .HasForeignKey(dl => dl.IdCompany);

                entity.HasOne(dl => dl.User)
                    .WithMany(u => u.detailLiquidations)
                    .HasForeignKey(dl => dl.IdUser);
            });

            modelBuilder.Entity<PasswordResetToken>(entity =>
            {
                entity.ToTable("PasswordResetTokens");
                entity.HasKey(t => t.Id);
                entity.Property(t => t.TokenHash).IsRequired().HasMaxLength(128);
                entity.Property(t => t.ExpiresAt).IsRequired();
                entity.Property(t => t.CreatedAt).IsRequired();
                entity.Property(t => t.Used).IsRequired();

                entity.HasIndex(t => t.TokenHash);

                entity.HasOne(t => t.User)
                    .WithMany()
                    .HasForeignKey(t => t.UserId);
            });

            // Inserta datos iniciales.
            modelBuilder.Entity<Company>().HasData(CreateCompanyDataSeed());
            modelBuilder.Entity<User>().HasData(CreateUserDataSeed());

           
            foreach (var relationship in modelBuilder.Model.GetEntityTypes().SelectMany(e => e.GetForeignKeys()))
            {
                // Evita borrados en cascada automáticos para no eliminar datos relacionados sin control.
                relationship.DeleteBehavior = DeleteBehavior.NoAction;
            }
        }

        //metodo para cargar empresas y usuarios
        private Company[] CreateCompanyDataSeed() { /* ... */ return new Company[] { }; }
        private User[] CreateUserDataSeed() { /* ... */ return new User[] { }; }
    }

    // comandos de migracion
    public class ApplicationDbContextFactory : IDesignTimeDbContextFactory<ApplicationDbContext>
    {
        
        public ApplicationDbContext CreateDbContext(string[] args)
        {
            // Obtiene la carpeta actual desde donde se ejecuta el comando.
            var directory = Directory.GetCurrentDirectory();
            // Busca la carpeta del proyecto API para encontrar appsettings.json.
            var apiPath = Path.Combine(directory, "PlataformaAutogestion.Api");
            // Si no encuentra la API en la carpeta actual, prueba una ruta relativa alternativa.
            if (!Directory.Exists(apiPath)) apiPath = Path.Combine(directory, "../PlataformaAutogestion.Api");

            // Usa la configuración del entorno activo y permite sobrescribir la base
            // destino con ConnectionStrings__DefaultConnection al ejecutar migraciones.
            var environment = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT")
                ?? Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");
            var configuration = new ConfigurationBuilder()
                .SetBasePath(Path.GetFullPath(apiPath))
                .AddJsonFile("appsettings.json", optional: false)
                .AddJsonFile($"appsettings.{environment}.json", optional: true)
                .AddEnvironmentVariables()
                .Build();

            // Construye las opciones del DbContext.
            var optionsBuilder = new DbContextOptionsBuilder<ApplicationDbContext>();
            // Configura SQL Server usando la connection string DefaultConnection.
            optionsBuilder.UseNpgsql(
                configuration.GetConnectionString("DefaultConnection"));

            // En migraciones no hay una request HTTP real, por eso no hay usuario logueado.
            return new ApplicationDbContext(optionsBuilder.Options, null!, false);
        }
    }
}
