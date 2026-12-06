using PlataformaAutogestion.Application.Interfaces;
using PlataformaAutogestion.Application.Models;
using PlataformaAutogestion.Application.Models.Request;
using PlataformaAutogestion.Domain.Entities;
using PlataformaAutogestion.Domain.Exceptions;
using PlataformaAutogestion.Domain.Interfaces;
using PlataformaAutogestion.Domain.Security;
using static PlataformaAutogestion.Domain.Enums.QuestionState;

namespace PlataformaAutogestion.Application.Services
{
    public class UserService : IUserService
    {
        private readonly IUserRepository _userRepository;
        private readonly ICompanyRepository _companyRepository;
        private readonly ICargoRepository _cargoRepository;
        private readonly IWorkdayRepository _workdayRepository;
        private readonly IHolidayService _holidayService;

        public UserService(IUserRepository userRepository, ICompanyRepository companyRepository, ICargoRepository cargoRepository, IWorkdayRepository workdayRepository, IHolidayService holidayService)
        {
            _userRepository = userRepository;
            _companyRepository = companyRepository;
            _cargoRepository = cargoRepository;
            _workdayRepository = workdayRepository;
            _holidayService = holidayService;
        }

        // Valida los datos laborales y devuelve el cargo elegido (de la misma empresa y activo).
        private async Task<Cargo> EnsureLaborDataAsync(int companyId, long cuil, DateTime fechaIngreso, int idCargo, int? excludeUserId)
        {
            if (!CuilValidator.IsValid(cuil))
                throw new OperationNotAllowedException("El CUIL no es válido: revisá los 11 dígitos y el dígito verificador.");

            if (fechaIngreso.Date > DateTime.UtcNow.Date)
                throw new OperationNotAllowedException("La fecha de ingreso no puede ser futura.");

            if (await _userRepository.CuilExistsInCompanyAsync(companyId, cuil, excludeUserId))
                throw new OperationNotAllowedException("Ya hay un empleado con ese CUIL en la empresa.");

            var cargo = await _cargoRepository.GetByIdAsync(idCargo);
            if (cargo == null || cargo.IdCompany != companyId)
                throw new OperationNotAllowedException("El cargo elegido no existe en tu empresa.");
            if (!cargo.IsActive)
                throw new OperationNotAllowedException("El cargo elegido está dado de baja.");

            return cargo;
        }

        private static string? Clean(string? value) =>
            string.IsNullOrWhiteSpace(value) ? null : value.Trim();

        public async Task<List<UserDTO>> GetAllAsync()
        {
            var users = await _userRepository.GetAllAsync();
            return users.Where(u => u.IsActive).Select(UserDTO.FromEntity).ToList();
        }

        public async Task<List<UserDTO>> GetAllByCompanyAsync(int companyId)
        {
            var users = await _userRepository.GetAllByCompanyAsync(companyId);
            return users.Where(u => u.IsActive).Select(UserDTO.FromEntity).ToList();
        }

        public async Task<UserDTO> GetByIdAsync(int id)
        {
            var user = await _userRepository.GetByIdAsync(id)
                ?? throw new EntityNotFoundException("User", id);

            return UserDTO.FromEntity(user);
        }

        private async Task EnsureUniqueAsync(string userName, string email)
        {
            if (await _userRepository.GetByUserNameAsync(userName) != null)
                throw new OperationNotAllowedException("Ya existe un usuario con ese nombre de usuario.");

            if (await _userRepository.GetByEmailAsync(email) != null)
                throw new OperationNotAllowedException("Ya existe un usuario con ese correo.");
        }

        public async Task<UserDTO> AddBySuperAdminAsync(UserCreateRequest request)
        {
            await EnsureUniqueAsync(request.UserName, request.Email);

            if (request.Role == Roles.SuperAdmin)
            {
                if (request.IdCompany != null)
                    throw new OperationNotAllowedException("SuperAdmin no debe tener empresa asociada.");
            }
            else
            {
                if (request.IdCompany == null)
                    throw new OperationNotAllowedException("IdCompany es requerido para este rol.");

                var company = await _companyRepository.GetByIdAsync(request.IdCompany.Value)
                    ?? throw new EntityNotFoundException("Company", request.IdCompany.Value);

                if (!company.IsActive)
                    throw new OperationNotAllowedException("No se pueden crear usuarios para una empresa desactivada.");
            }

            var user = new User
            {
                Name = request.Name,
                Email = request.Email,
                UserName = request.UserName,
                Password = PasswordHasher.Hash(request.Password),
                role = request.Role,
                IdCompany = request.IdCompany,
                CreationDate = DateTime.UtcNow
            };

            await _userRepository.AddAsync(user);
            return UserDTO.FromEntity(user);
        }

        public async Task<UserDTO> AddByAdminAsync(UserCreateByAdminRequest request, int companyId)
        {
            var company = await _companyRepository.GetByIdAsync(companyId)
                ?? throw new EntityNotFoundException("Company", companyId);
            if (!company.IsActive)
                throw new OperationNotAllowedException("No se pueden crear usuarios para una empresa desactivada.");

            await EnsureUniqueAsync(request.UserName, request.Email);
            var cargo = await EnsureLaborDataAsync(companyId, request.Cuil, request.FechaIngreso, request.IdCargo, null);

            var user = new User
            {
                Name = request.Name,
                Email = request.Email,
                UserName = request.UserName,
                Password = PasswordHasher.Hash(request.Password),
                role = Roles.Empleado,
                IdCompany = companyId,
                CreationDate = DateTime.UtcNow,
                Cuil = request.Cuil,
                FechaIngreso = DateTime.SpecifyKind(request.FechaIngreso.Date, DateTimeKind.Utc),
                Legajo = Clean(request.Legajo),
                ObraSocial = Clean(request.ObraSocial),
                Modalidad = Modalidades.Jornalizado,
                IdCargo = cargo.Id
            };

            await _userRepository.AddAsync(user);
            user.Cargo = cargo;
            return UserDTO.FromEntity(user);
        }

        public async Task UpdateRoleAsync(int id, UserUpdateRoleRequest request)
        {
            var user = await _userRepository.GetByIdAsync(id)
                ?? throw new EntityNotFoundException("User", id);

            if (request.Role == Roles.SuperAdmin)
                throw new OperationNotAllowedException("No se puede asignar el rol SuperAdmin desde esta operación.");

            user.role = request.Role;

            await _userRepository.UpdateAsync(user);
        }

        public async Task UpdateEmployeeAsync(int id, UserUpdateByAdminRequest request, int companyId)
        {
            var user = await _userRepository.GetByIdAsync(id)
                ?? throw new EntityNotFoundException("User", id);

            if (user.IdCompany != companyId || user.role != Roles.Empleado)
                throw new ForbiddenException();

            var userNameOwner = await _userRepository.GetByUserNameAsync(request.UserName);
            if (userNameOwner != null && userNameOwner.Id != id)
                throw new OperationNotAllowedException("Ya existe un usuario con ese nombre de usuario.");

            var emailOwner = await _userRepository.GetByEmailAsync(request.Email);
            if (emailOwner != null && emailOwner.Id != id)
                throw new OperationNotAllowedException("Ya existe un usuario con ese correo.");

            var cargo = await EnsureLaborDataAsync(companyId, request.Cuil, request.FechaIngreso, request.IdCargo, id);

            user.Name = request.Name;
            user.Email = request.Email;
            user.UserName = request.UserName;
            user.Cuil = request.Cuil;
            user.FechaIngreso = DateTime.SpecifyKind(request.FechaIngreso.Date, DateTimeKind.Utc);
            user.Legajo = Clean(request.Legajo);
            user.ObraSocial = Clean(request.ObraSocial);
            user.IdCargo = cargo.Id;

            if (!string.IsNullOrWhiteSpace(request.Password))
                user.Password = PasswordHasher.Hash(request.Password);

            // Jornadas sin valor hora congelado (anteriores a los cargos): se fijan ahora con el cargo asignado.
            var unpriced = (await _workdayRepository.GetByUserAsync(id))
                .Where(w => w.ValorHoraAplicado <= 0 && w.Estado != StatusDay.Desaprobada).ToList();
            var holidays = unpriced.Count > 0
                ? await HolidayPayRule.LoadHolidaysAsync(_holidayService, unpriced.Select(w => w.DateEntry))
                : new HashSet<DateTime>();

            await _userRepository.UpdateAsync(user);

            foreach (var workday in unpriced)
            {
                (workday.ValorHoraAplicado, workday.EsFeriado) = HolidayPayRule.HourlyRateFor(workday.DateEntry, cargo, holidays);
                await _workdayRepository.UpdateAsync(workday);
            }
        }

        public async Task UpdateProfileAsync(int id, UserUpdateProfileRequest request)
        {
            var user = await _userRepository.GetByIdAsync(id)
                ?? throw new EntityNotFoundException("User", id);

            var emailOwner = await _userRepository.GetByEmailAsync(request.Email);
            if (emailOwner != null && emailOwner.Id != id)
                throw new OperationNotAllowedException("Ya existe un usuario con ese correo.");

            user.Name = request.Name;
            user.Email = request.Email;

            if (!string.IsNullOrWhiteSpace(request.Password))
                user.Password = PasswordHasher.Hash(request.Password);

            await _userRepository.UpdateAsync(user);
        }

        // Devuelve true si se dio de baja (baja lógica) y false si se eliminó definitivamente
        public async Task<bool> DeleteAsync(int id, int? companyId = null)
        {
            var user = await _userRepository.GetByIdAsync(id)
                ?? throw new EntityNotFoundException("User", id);

            // Verifica aislamiento multitenant cuando lo llama un Admin
            if (companyId.HasValue && user.IdCompany != companyId.Value)
                throw new OperationNotAllowedException("No puedes eliminar usuarios de otra empresa.");

            if (companyId.HasValue && user.role != Roles.Empleado)
                throw new ForbiddenException();

            // Con historial no se borra: se da de baja para no romper liquidaciones ya cerradas
            if (await _userRepository.HasRelatedDataAsync(id))
            {
                user.IsActive = false;
                await _userRepository.UpdateAsync(user);
                return true;
            }

            await _userRepository.DeleteAsync(user);
            return false;
        }
    }
}
