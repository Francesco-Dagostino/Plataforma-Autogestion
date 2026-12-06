using PlataformaAutogestion.Application.Models;
using PlataformaAutogestion.Application.Models.Request;
using System;
using System.Collections.Generic;
using System.Text;

namespace PlataformaAutogestion.Application.Interfaces
{
    public interface IWorkdayService
    {
        Task<List<WorkdayDTO>> GetByUserAsync(int userId);
        Task<List<WorkdayDTO>> GetPendingByCompanyAsync(int companyId);
        Task<List<WorkdayDTO>> GetResolvedByCompanyAsync(int companyId);
        Task<List<WorkdayDTO>> GetIncompleteByCompanyAsync(int companyId);
        Task<FichajeResponseDTO> FicharAsync(FicharRequest request, int userId);
        Task<WorkdayDTO> CompletarAsync(string id, CompletarJornadaRequest request, int userId);
        Task<WorkdayDTO> AddAsync(WorkdayCreateRequest request, int userId);
        Task<WorkdayDTO> UpdateAsync(string id, WorkdayCreateRequest request, int userId);
        Task ApproveAsync(string id, int companyId);
        Task RejectAsync(string id, int companyId, string motivoRechazo);
    }
}
