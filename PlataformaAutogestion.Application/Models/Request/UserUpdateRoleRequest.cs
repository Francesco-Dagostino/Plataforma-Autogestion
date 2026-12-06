using System.ComponentModel.DataAnnotations;
using static PlataformaAutogestion.Domain.Enums.QuestionState;

namespace PlataformaAutogestion.Application.Models.Request
{
    public class UserUpdateRoleRequest
    {
        [Required]
        [EnumDataType(typeof(Roles), ErrorMessage = "Rol inválido.")]
        public Roles Role { get; set; }
    }
}