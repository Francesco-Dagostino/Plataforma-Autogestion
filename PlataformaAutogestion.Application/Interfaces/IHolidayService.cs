using PlataformaAutogestion.Application.DTOs;

namespace PlataformaAutogestion.Application.Interfaces
{
    public interface IHolidayService
    {
        Task<IEnumerable<HolidayDTO>> GetHolidaysByYearAsync(int year);
        // Igual, pero lanza OperationNotAllowedException si la API falla (para cálculos de pago).
        Task<IEnumerable<HolidayDTO>> GetHolidaysStrictAsync(int year);
        Task<bool> IsHolidayAsync(DateTime date);
    }
}