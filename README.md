# Plataforma de Autogestión de Horas y Nómina — Backend API

API REST del Trabajo Práctico Integrador (TPI) de Programación 4. Permite a empresas gestionar la carga de **jornadas laborales**, su **aprobación** y la **liquidación mensual de haberes**, con recibos en PDF y archivo TXT para lote bancario. Es multi-empresa: cada usuario solo ve los datos de su empresa.

## Integrantes

- Danilo Mercado
- Francesco D'agostino
- Facundo Nieva

## Demo y despliegue

- **Frontend:** https://plataforma-autogestion-web.vercel.app/login
- **Repo del frontend:** `Plataforma-Autogestion-Web`
- **API:** Render. Swagger solo se habilita en Development (local), en `/swagger`.
- **Health check:** `GET /health` → `{"status":"ok"}`

> El plan gratuito de Render duerme el servicio por inactividad: la primera petición puede tardar unos segundos.

```
Vercel (React)  ──►  Render (API .NET 10, Docker)  ──►  Supabase (PostgreSQL)
                          │
                          ├─► API de feriados (argentinadatos.com)
                          └─► Brevo (envío de mails por HTTPS)
```

| Pieza | Servicio |
|---|---|
| Frontend | Vercel |
| API | Render (Web Service con `Dockerfile`) |
| Base de datos | Supabase (PostgreSQL) |
| Correo | Brevo por HTTPS. Sin `ApiKey` usa SMTP; sin credenciales simula el envío |
| CI | GitHub Actions: build en Release en cada push o PR a `main` |

Detalle del deploy en [`deploy/RENDER.md`](deploy/RENDER.md). Las migraciones **no** se aplican al arrancar: se corren aparte (`deploy/supabase-migrations.sql` o `dotnet ef database update`).

## Arquitectura (Clean Architecture)

| Proyecto | Responsabilidad |
|---|---|
| `PlataformaAutogestion.Domain` | Entidades, enums, excepciones, interfaces de repositorios |
| `PlataformaAutogestion.Application` | Servicios de negocio, DTOs, requests y responses |
| `PlataformaAutogestion.Infrastructure` | `ApplicationDbContext`, repositorios, migraciones, Auth, Email, Feriados |
| `PlataformaAutogestion.Api` | Controllers, `Program.cs`, middleware de excepciones |

Flujo: `Controller → IService → Service → Repository` (repositorio genérico `BaseRepository<T>`), con inyección de dependencias en `Program.cs`.

## Stack

- C# · ASP.NET Core Web API · .NET 10
- Entity Framework Core (Code First) + Npgsql → **PostgreSQL**
- JWT Bearer con roles y claims; MFA (TOTP) para el SuperAdmin
- QuestPDF (recibos PDF)
- Swagger / OpenAPI
- `HttpClientFactory` (feriados y correo)

## Entidades

`Company`, `User`, `Workday`, `Liquidation`, `DetailLiquidation`, `Notification`, `RateHistory`, `PasswordResetToken`.

## Roles

| Rol | Qué hace |
|---|---|
| **SuperAdmin** | Gestiona empresas, da de alta al Admin de cada empresa y crea usuarios. No pertenece a ninguna empresa. Login con MFA obligatorio. |
| **Admin** | Gestiona su empresa y empleados, aprueba o rechaza jornadas, define valor hora y tope de horas, simula y cierra liquidaciones, descarga reportes, ve estadísticas y avisos. |
| **Empleado** | Carga y edita sus jornadas, estima su sueldo del mes, ve sus liquidaciones y descarga su recibo. |

## Funcionalidades

- Gestión de empresas por el SuperAdmin y de empleados por el Admin (alta, edición y baja).
- Autenticación JWT con roles; **MFA (TOTP)** obligatorio para el SuperAdmin; recuperación de contraseña por mail.
- Carga de jornadas, edición mientras estén pendientes, y estimación del sueldo del mes para el Empleado.
- Aprobación y rechazo de jornadas (el rechazo exige motivo), con historial para el Admin.
- Edición de datos de la empresa, valor hora, valor hora de feriado y tope de horas diarias por su Admin.
- Las horas de fin de semana o feriado se pagan con el **valor hora de feriado** de la empresa (por defecto, el doble del normal). Lo usan la liquidación, la estimación del empleado y las estadísticas.
- Historial de valores hora: cada cambio queda registrado con fecha, valor anterior y usuario.
- Avisos internos para el Admin cuando un empleado carga o modifica una jornada (dentro del sistema, sin correo).
- Estadísticas mensuales para el Admin: horas aprobadas, pendientes y rechazadas, costo estimado y rendimiento por empleado.
- Simulación y cierre mensual de liquidaciones, y anulación de liquidaciones cerradas.
- Reportes: recibos PDF y TXT para lote bancario.
- Consumo de la API externa de feriados con `HttpClientFactory`.
- Historial de jornadas paginado y ordenable por estado; tema claro/oscuro en el frontend.

## Reglas de negocio

- Todo usuario pertenece a una empresa, excepto el SuperAdmin. Los Admin gestionan solo su empresa.
- Solo el Empleado carga horas; el Admin únicamente aprueba o rechaza las de sus empleados.
- No se puede registrar más de una jornada por día (salvo que la anterior haya sido rechazada).
- Las jornadas nacen `Pendiente`. El Empleado solo puede editarlas mientras estén pendientes. Aprobadas o rechazadas ya no cambian.
- Al rechazar es obligatorio indicar el motivo (3 a 250 caracteres).
- Una jornada que supera el tope diario de la empresa se rechaza al cargarla o editarla.
- El valor por hora lo define el Admin de la empresa; el SuperAdmin no lo modifica.
- El nombre de usuario y el correo son únicos en todo el sistema.
- No se puede eliminar una empresa que tenga datos asociados.
- Un empleado con jornadas o liquidaciones no se borra: se lo da de baja (baja lógica). Deja de aparecer, no puede iniciar sesión y su historial se conserva para que las liquidaciones cerradas sigan cuadrando.
- Solo las jornadas aprobadas participan en el cierre mensual.
- Una empresa no puede tener más de una liquidación cerrada por mes y año. Para rehacerla hay que anularla.
- Las consultas se filtran por empresa con filtros globales de EF Core, según el `IdCompany` del token.

## Seguridad

JWT Bearer. El token incluye claims de identificación, rol e `IdCompany`.

### MFA del SuperAdmin (TOTP)

El SuperAdmin no recibe el JWT definitivo solo con usuario y contraseña. El login responde con un token temporal (5 minutos, sin rol y con otra audiencia, por lo que la API de negocio lo rechaza) que solo sirve en `/api/Auth/mfa/*`:

1. **Primer ingreso:** `POST /api/Auth/mfa/setup` devuelve la URI `otpauth://` para el QR (Google Authenticator, Microsoft Authenticator, etc.). El MFA queda activo al confirmar el primer código en `mfa/verify`.
2. **Ingresos siguientes:** `POST /api/Auth/mfa/verify` con el código de 6 dígitos entrega el JWT real.

Cinco códigos incorrectos bloquean los intentos del usuario por 5 minutos. El secreto TOTP se guarda cifrado (AES-256-GCM) con la clave `Mfa__EncryptionKey`. Admin y Empleado no usan MFA.

## Endpoints

Entre paréntesis, el rol que puede usarlo. Sin rol: cualquier usuario autenticado, o público si se aclara.

### Auth (`/api/Auth`)
| Método | Ruta | Descripción |
|---|---|---|
| POST | `/login` | Login (público) |
| POST | `/mfa/setup` | Alta del MFA (token temporal, SuperAdmin) |
| POST | `/mfa/verify` | Verifica el código MFA (token temporal, SuperAdmin) |
| POST | `/forgot-password` | Pide el mail de recuperación (público) |
| POST | `/reset-password` | Cambia la contraseña con el token (público) |

### Empresas (`/api/Company`)
| Método | Ruta | Rol |
|---|---|---|
| GET, POST | `/` | SuperAdmin |
| GET, PUT, DELETE | `/{id}` | SuperAdmin |
| PUT | `/{id}/estado`, `/{id}/acceso-historial` | SuperAdmin |
| GET | `/{id}/historial`, `/{id}/resumen` | SuperAdmin |
| GET, PUT | `/mi-empresa` | Admin |
| GET | `/tope-horas` | Admin, Empleado |
| PUT | `/tope-horas`, `/valor-hora`, `/valor-hora-feriado` | Admin (sin valor de feriado vuelve al doble del normal) |
| GET | `/historial-valores` (del más nuevo al más viejo), `/consulta-historial` | Admin |

### Usuarios (`/api/User`)
| Método | Ruta | Rol |
|---|---|---|
| GET, PUT | `/me` | Autenticado |
| GET | `/Mi Empresa` | Admin |
| POST | `/` | SuperAdmin |
| PUT | `/{id}` (cambia el rol) | SuperAdmin |
| POST | `/CrearEmpleado` | Admin |
| PUT | `/empleado/{id}` | Admin |
| DELETE | `/{id}` | Admin, SuperAdmin |

### Jornadas (`/api/Workday`)
| Método | Ruta | Rol |
|---|---|---|
| GET | `/mis-horas` | Autenticado |
| POST | `/cargar` | Empleado |
| PUT | `/{id}` (solo jornada pendiente) | Empleado |
| GET | `/PendientesDeAprobacion`, `/Historial` | Admin |
| PUT | `/aprobar/{id}` | Admin |
| PUT | `/rechazar/{id}` (body: `{ "motivoRechazo": "..." }`) | Admin |

### Liquidaciones
| Método | Ruta | Rol |
|---|---|---|
| POST | `/api/Liquidation/simular` | Admin |
| POST | `/api/Liquidation/cerrar-mes` | Admin |
| GET | `/api/Liquidation/cierre-mes` | Admin |
| DELETE | `/api/Liquidation/{id}` (anula) | Admin |
| GET | `/api/Liquidation/empleado/{userId}/simular` | Autenticado |
| GET | `/api/DetailLiquidation/mis-liquidaciones` | Autenticado |
| GET | `/api/DetailLiquidation/porLiquidacion/{id}` | Admin |

### Reportes (`/api/reports`)
| Método | Ruta | Rol |
|---|---|---|
| GET | `/recibos/{id}` (PDF) | Admin |
| GET | `/banco/{id}` (TXT de lote bancario) | Admin |
| GET | `/mi-recibo/{detailId}` (PDF) | Empleado |

### Avisos y estadísticas
| Método | Ruta | Rol |
|---|---|---|
| GET | `/api/Notification` (últimos avisos y cantidad sin leer) | Admin |
| PUT | `/api/Notification/{id}/leer`, `/api/Notification/leer-todas` | Admin |
| GET | `/api/estadisticas?month=10&year=2026` (sin parámetros usa el mes actual) | Admin |

Los avisos se generan al cargar o modificar una jornada y se marcan como leídos solos cuando el Admin la aprueba o rechaza. El panel los consulta cada 30 segundos.

### Feriados y salud
| Método | Ruta | Rol |
|---|---|---|
| GET | `/api/Holidays/{year}`, `/api/Holidays/check?date=yyyy-MM-dd` | Público |
| GET | `/health` | Público |

## Configuración

Copiá `PlataformaAutogestion.Api/appsettings.Example.json` a `appsettings.Development.json` (no se versiona) y completá los valores. En producción se cargan como variables de entorno de Render (`Seccion__Clave`).

| Variable | Descripción |
|---|---|
| `ConnectionStrings__DefaultConnection` | Cadena Npgsql. En Supabase: *Session pooler* con `SSL Mode=Require` |
| `AutenticacionService__SecretForKey` | Secreto JWT (mínimo 32 bytes) |
| `AutenticacionService__Issuer` / `__Audience` | Emisor y audiencia del JWT |
| `Mfa__EncryptionKey` | Clave AES de 32 bytes en Base64 (por ejemplo `openssl rand -base64 32`) |
| `HolidayApi__BaseUrl` / `__TimeoutSeconds` | API de feriados. Ej.: `https://api.argentinadatos.com/v1/feriados/` y `10` |
| `EmailService__ApiKey` | API key de Brevo (envío por HTTPS) |
| `EmailService__SenderEmail` / `__SenderName` | Remitente de los mails |
| `EmailService__SmtpHost` / `__SmtpPort` / `__SenderPassword` | Solo si se usa SMTP en vez de Brevo |
| `FrontendUrl` | URL del frontend en Vercel, sin barra final (links de mail y CORS) |
| `Cors__AllowedOrigins__0`, `__1`… | Orígenes extra permitidos |

> No subas secretos a Git. En Render el SMTP (puertos 25, 465 y 587) está bloqueado en el plan Free: por eso se usa Brevo por HTTPS.

## Ejecución local

Requisitos: .NET 10 SDK y PostgreSQL.

```bash
git clone https://github.com/Francesco-Dagostino/Plataforma-Autogestion.git
cd Plataforma-Autogestion

# 1. Configurar appsettings.Development.json (ver Configuración)
# 2. Aplicar migraciones
dotnet ef database update --project PlataformaAutogestion.Infrastructure --startup-project PlataformaAutogestion.Api

# 3. Levantar la API
dotnet run --project PlataformaAutogestion.Api
```

Swagger: `http://localhost:5201/swagger` o `https://localhost:7262/swagger`. El frontend local corre en `http://localhost:5173` y apunta a la API con `VITE_API_URL`.

### Docker

```bash
docker build -t plataforma-autogestion-api .
docker run -p 10000:10000 --env-file .env plataforma-autogestion-api
```
La imagen escucha en `$PORT` (10000 por defecto) e incluye las fuentes que necesita QuestPDF en Linux.

## CI

`.github/workflows/main_plataforma-autogestion-tpi.yml` compila la solución en Release con cada push o PR a `main`. El deploy a Render lo hace Render desde el repositorio.

## Requerimientos del TPI

- [x] Clean Architecture en proyectos separados
- [x] Entidades, repositorios (genérico) y servicios con inyección de dependencias
- [x] `ApplicationDbContext`, migraciones y snapshot de EF Core (Code First)
- [x] Controllers con servicios inyectados
- [x] Autenticación JWT con roles y `AuthController`
- [x] Persistencia en base relacional (PostgreSQL)
- [x] Consumo de servicio externo con `HttpClientFactory`
- [x] Secretos por variables de entorno
- [x] CI con GitHub Actions y deploy en la nube (Render + Vercel + Supabase)
