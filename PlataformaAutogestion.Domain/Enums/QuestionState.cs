using System;
using System.Collections.Generic;
using System.Text;

namespace PlataformaAutogestion.Domain.Enums
{
    public class QuestionState
    {
        public enum Roles
        {
            Empleado,
            Admin,
            SuperAdmin
        }

        // Forma de liquidar el sueldo. Hoy solo por hora; si hace falta se agrega Mensualizado.
        public enum Modalidades
        {
            Jornalizado
        }

        public enum StatusDay
        {
            Aprobada,
            Desaprobada,
            Pendiente
        }
    }
}
