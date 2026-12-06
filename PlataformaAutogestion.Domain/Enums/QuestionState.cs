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
            Pendiente,
            // Jornada abierta con QR (hay entrada pero falta la salida). No se aprueba ni se liquida.
            // Va al final del enum: los valores guardados de los otros estados no cambian.
            Incompleta
        }

        // Cómo se cargó la jornada: a mano (solicitud de corrección) o fichando el QR del local.
        public enum OrigenJornada
        {
            Manual,
            Qr
        }
    }
}
