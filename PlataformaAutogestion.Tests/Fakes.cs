using PlataformaAutogestion.Application.DTOs;
using PlataformaAutogestion.Application.Interfaces;
using PlataformaAutogestion.Application.Models;
using PlataformaAutogestion.Domain.Entities;
using PlataformaAutogestion.Domain.Exceptions;
using PlataformaAutogestion.Domain.Interfaces;

namespace PlataformaAutogestion.Tests
{
    // Repositorio en memoria: sin base de datos ni filtros de tenant (los servicios validan la empresa por su cuenta).
    public class FakeRepo<T> : IBaseRepository<T> where T : class
    {
        public List<T> Items { get; } = new();
        private int _nextId = 1;

        public Task<List<T>> GetAllAsync() => Task.FromResult(Items.ToList());

        public Task<T?> GetByIdAsync<TId>(TId id) where TId : notnull =>
            Task.FromResult(Items.FirstOrDefault(i => Equals(typeof(T).GetProperty("Id")!.GetValue(i), id)));

        public Task<T> AddAsync(T entity)
        {
            var idProp = typeof(T).GetProperty("Id")!;
            if (idProp.PropertyType == typeof(int) && (int)idProp.GetValue(entity)! == 0)
                idProp.SetValue(entity, _nextId++);
            Items.Add(entity);
            return Task.FromResult(entity);
        }

        public Task UpdateAsync(T entity) => Task.CompletedTask;
        public Task DeleteAsync(T entity) { Items.Remove(entity); return Task.CompletedTask; }
        public Task<int> SaveChangesAsync() => Task.FromResult(0);
    }

    public class FakeCargoRepo : FakeRepo<Cargo>, ICargoRepository
    {
        public Func<int, bool> ActiveUsers { get; set; } = _ => false;
        public Task<List<Cargo>> GetAllByCompanyAsync(int companyId) => Task.FromResult(Items.Where(c => c.IdCompany == companyId).ToList());
        public Task<bool> HasActiveUsersAsync(int cargoId) => Task.FromResult(ActiveUsers(cargoId));
    }

    public class FakeRateHistoryRepo : FakeRepo<RateHistory>, IRateHistoryRepository
    {
        public Task<List<RateHistory>> GetLatestByCompanyAsync(int companyId, int take) =>
            Task.FromResult(Items.Where(r => r.IdCompany == companyId).Take(take).ToList());
    }

    public class FakeUserRepo : FakeRepo<User>, IUserRepository
    {
        public Task<User?> GetByUserNameAsync(string userName) => Task.FromResult(Items.FirstOrDefault(u => u.UserName == userName));
        public Task<User?> GetByEmailAsync(string email) => Task.FromResult(Items.FirstOrDefault(u => u.Email == email));
        public Task<List<User>> GetAllByCompanyAsync(int companyId) => Task.FromResult(Items.Where(u => u.IdCompany == companyId).ToList());
        public Task<User?> GetByIdWithDetailsAsync(int id) => GetByIdAsync(id);
        public Task<bool> HasRelatedDataAsync(int id) => Task.FromResult(false);
        public Task<bool> TryAvanzarPasoFichajeAsync(int userId, long paso)
        {
            var user = Items.FirstOrDefault(u => u.Id == userId);
            if (user == null || (user.UltimoPasoFichaje.HasValue && user.UltimoPasoFichaje.Value >= paso)) return Task.FromResult(false);
            user.UltimoPasoFichaje = paso;
            return Task.FromResult(true);
        }
        public Task<bool> CuilExistsInCompanyAsync(int companyId, long cuil, int? excludeUserId = null) =>
            Task.FromResult(Items.Any(u => u.IdCompany == companyId && u.Cuil == cuil && u.Id != excludeUserId));
    }

    public class FakeCompanyRepo : FakeRepo<Company>, ICompanyRepository
    {
        public Task<bool> CuitExistsAsync(long cuit, int? excludeId = null) => Task.FromResult(Items.Any(c => c.Cuit == cuit && c.Id != excludeId));
        public Task<bool> HasRelatedDataAsync(int id) => Task.FromResult(false);
    }

    public class FakeWorkdayRepo : IWorkdayRepository
    {
        public List<Workday> Items { get; } = new();
        public Task<List<Workday>> GetAllAsync() => Task.FromResult(Items.ToList());
        public Task<Workday?> GetByIdAsync<TId>(TId id) where TId : notnull => Task.FromResult(Items.FirstOrDefault(w => w.Id == (string)(object)id));
        public Task<Workday> AddAsync(Workday entity) { Items.Add(entity); return Task.FromResult(entity); }
        public Task UpdateAsync(Workday entity) => Task.CompletedTask;
        public Task DeleteAsync(Workday entity) { Items.Remove(entity); return Task.CompletedTask; }
        public Task<int> SaveChangesAsync() => Task.FromResult(0);
        public Task<List<Workday>> GetAllByCompanyAsync(int companyId) => Task.FromResult(Items.Where(w => w.IdCompany == companyId).ToList());
        public Task<List<Workday>> GetByUserAsync(int userId) => Task.FromResult(Items.Where(w => w.IdUser == userId).ToList());
        // Mismos filtros que el repositorio real.
        public Task<List<Workday>> GetPendingByCompanyAsync(int companyId) => Task.FromResult(Items.Where(w => w.IdCompany == companyId && w.Estado == PlataformaAutogestion.Domain.Enums.QuestionState.StatusDay.Pendiente).ToList());
        public Task<List<Workday>> GetResolvedByCompanyAsync(int companyId) => Task.FromResult(Items.Where(w => w.IdCompany == companyId && (w.Estado == PlataformaAutogestion.Domain.Enums.QuestionState.StatusDay.Aprobada || w.Estado == PlataformaAutogestion.Domain.Enums.QuestionState.StatusDay.Desaprobada)).ToList());
        public Task<List<Workday>> GetIncompleteByCompanyAsync(int companyId) => Task.FromResult(Items.Where(w => w.IdCompany == companyId && w.Estado == PlataformaAutogestion.Domain.Enums.QuestionState.StatusDay.Incompleta).ToList());
        public Task<List<Workday>> GetByCompanyAndPeriodAsync(int companyId, DateTime from, DateTime to) => Task.FromResult(new List<Workday>());
    }

    // Para los tests que no fichan: ningún código es válido.
    public class FakeFichajeCodes : IFichajeCodeService
    {
        public Task<FichajeQrDTO> GenerarQrAsync(int companyId) => throw new NotSupportedException();
        public Task<FichajeCodigoResultado> ValidarCodigoAsync(int companyId, string codigo) => Task.FromResult(new FichajeCodigoResultado(FichajeCodigoEstado.Invalido));
    }

    public class FakeHolidayService : IHolidayService
    {
        public HashSet<DateTime> Holidays { get; } = new();
        public bool Fail { get; set; }
        public Task<IEnumerable<HolidayDTO>> GetHolidaysByYearAsync(int year) => GetHolidaysStrictAsync(year);
        public Task<IEnumerable<HolidayDTO>> GetHolidaysStrictAsync(int year)
        {
            if (Fail) throw new OperationNotAllowedException("No se pudo verificar los feriados en este momento.");
            return Task.FromResult<IEnumerable<HolidayDTO>>(Holidays.Where(h => h.Year == year).Select(h => new HolidayDTO { Date = h, Type = "inamovible" }).ToList());
        }
        public Task<bool> IsHolidayAsync(DateTime date) => Task.FromResult(Holidays.Contains(date.Date));
    }

    public class FakeNotificationService : INotificationService
    {
        public Task NotifyWorkdayLoadedAsync(Workday workday, string userName, bool edited) => Task.CompletedTask;
        public Task<NotificationListResponse> GetByCompanyAsync(int companyId) => Task.FromResult(new NotificationListResponse());
        public Task MarkAsReadAsync(int companyId, int id) => Task.CompletedTask;
        public Task MarkAllAsReadAsync(int companyId) => Task.CompletedTask;
        public Task MarkWorkdayHandledAsync(int companyId, string workdayId) => Task.CompletedTask;
    }
}
