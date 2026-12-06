# 📋 Tablero Kanban Integrado: TPI Programación 4 & TIF (Clean Architecture)

> **Regla de oro del equipo:** Trabajo secuencial por etapas. Todo feature debe respetar el flujo: `Controller` -> `IService` -> `Service`.

---

## 🛠️ ETAPA 1: Los Cimientos y el Modelo de Datos (Días 1 a 3)
*Objetivo: Dejar el repositorio limpio, la base de datos local conectada y el esquema de tablas funcionando.*

- [x] **Tarjeta 1: Limpieza Total de la Solución**
  - **Responsable:** Danilo Mercado
  - **Capa:** API / Application / Infrastructure
  - *Descripción:* Eliminar archivos por defecto (`Class1.cs`, `WeatherForecastController`). Dejar las capas limpias.

- [x] **Tarjeta 2: DbContext y Repositorio Genérico (Interfaces)**
  - **Responsable:** Francesco D'agostino
  - **Capa:** Domain / Infrastructure / API
  - *Descripción:* Crear `ApplicationDbContext`. Crear la interfaz `IBaseRepository<T>` en Domain y su implementación `BaseRepository<T>` en Infrastructure. Inyectar en `Program.cs`.

- [x] **Tarjeta 3: Configuración de Entidades con Fluent API**
  - **Responsable:** Facundo Nieva
  - **Capa:** Domain / Infrastructure
  - *Descripción:* Escribir mapeo de `User`, `Company`, `Workday`, `Liquidation`, `DetailLiquidation`. Definir PKs, FKs y `DeleteBehavior.NoAction`.

- [x] **Tarjeta 4: Primera Migración Base**
  - **Responsable:** Danilo Mercado
  - **Capa:** Infrastructure / BD
  - *Descripción:* Correr `Add-Migration InitialCreate` y `Update-Database` para impactar BD. Excluir `appsettings.json` de Git y crear `appsettings.Example.json`.

- [x] **Tarjeta 5: Seed Data Inicial**
  - **Responsable:** Francesco D'agostino
  - **Capa:** Infrastructure / BD
  - *Descripción:* Configurar `HasData` en `ApplicationDbContext` para empresa y usuario SuperAdmin iniciales. Correr migración `SeedData`.

---

## 🏢 ETAPA 2: Módulo Empresas y Empleados (Días 4 a 6)
*Objetivo: CRUD completo de empresas y usuarios con sus validaciones.*

- [x] **Tarjeta 6: Arquitectura Gestión de Empresas (Módulo 1)**
  - **Responsable:** Francesco D'agostino
  - **Capa:** Application / API
  - *Descripción:* 1. Crear `ICompanyRepository` y `CompanyRepository`.
    2. Crear interfaz `ICompanyService` en Application.
    3. Crear `CompanyService` con DTOs (`CompanyDTO`, `CompanyCreateRequest`) y excepciones custom.
    4. Crear `CompanyController` con CRUD completo.

- [x] **Tarjeta 7: Arquitectura Gestión de Empleados (Módulo 2)**
  - **Responsable:** Facundo Nieva
  - **Capa:** Application / API
  - *Descripción:* 1. Crear `IUserRepository` y `UserRepository` con métodos `GetAllByCompanyAsync`, `GetByEmailAsync`, `GetByUserNameAsync`.
    2. Crear interfaz `IUserService` en Application.
    3. Crear `UserService` con DTOs (`UserDTO`, `UserCreateRequest`). Rol siempre `Empleado` al crear.
    4. Crear `UserController` con CRUD completo y endpoint `GET /company/{companyId}`.

- [x] **Tarjeta 8: Serialización de Enums como String**
  - **Responsable:** Francesco D'agostino
  - **Capa:** API
  - *Descripción:* Configurar `JsonStringEnumConverter` en `Program.cs` para que `Roles` y `StatusDay` se serialicen como string en toda la API.

---

## 🔒 ETAPA 3: Seguridad y Filtro Multi-Empresa (Días 7 a 9)
*Objetivo: Autenticación JWT, autorización por roles y aislamiento de datos por empresa.*

- [x] **Tarjeta 9: Arquitectura de Autenticación (Módulo 6)**
  - **Responsable:** Danilo Mercado
  - **Capa:** Application / API
  - *Descripción:* 1. Crear interfaz `IAuthService` en Application.
    2. Crear `AuthService` con lógica de verificación de credenciales y generación de JWT.
    3. Crear `AuthController` con endpoints `POST /api/auth/login` y `POST /api/auth/recuperar-password`.
    4. Registrar JWT en `Program.cs` con `AddAuthentication` y `AddJwtBearer`.

- [x] **Tarjeta 10: Middleware de Autorización por Roles**
  - **Responsable:** Francesco D'agostino
  - **Capa:** API
  - *Descripción:* Agregar `[Authorize]` y `[Authorize(Roles = "...")]` en controllers según corresponda. `CompanyController` solo SuperAdmin. `UserController` solo Admin. Agregar `app.UseAuthentication()` en `Program.cs`.

- [x] **Tarjeta 11: Filtro Global Multi-Empresa (Multitenancy)**
  - **Responsable:** Francesco D'agostino
  - **Capa:** Infrastructure
  - *Descripción:* Inyectar `IHttpContextAccessor` en `ApplicationDbContext`. Configurar `HasQueryFilter` en `User`, `Workday`, `Liquidation` y `DetailLiquidation` para filtrar automáticamente por `IdCompany` del token JWT.

---

## ⏱️ ETAPA 4: Módulo Jornadas (Días 10 a 11)
*Objetivo: Carga de horas por operarios, validación de topes y aprobación por admin.*

- [x] **Tarjeta 12: Arquitectura Lógica de Jornadas (Módulo 3 - Reglas)**
  - **Responsable:** Facundo Nieva
  - **Capa:** Application
  - *Descripción:* Crear `IWorkdayRepository` y `WorkdayRepository`. Crear interfaz `IWorkdayService` y `WorkdayService`. Validar tope de horas diarias contra `ParameterSystem` de la empresa. Inmutabilidad si estado es `Aprobada` o `Desaprobada`.

- [x] **Tarjeta 13: Controladores de Jornadas (Módulo 3 - Endpoints)**
  - **Responsable:** Danilo Mercado
  - **Capa:** API
  - *Descripción:* Crear `WorkdayController`. Endpoints para Operario: `POST /api/workday/cargar`, `GET /api/workday/mis-horas`. Endpoints para Admin: `GET /api/workday/pendientes`, `PUT /api/workday/aprobar/{id}`, `PUT /api/workday/rechazar/{id}`.

---

## 💰 ETAPA 5: Liquidación, Reportes y Servicios Externos (Días 12 a 13)
*Objetivo: Cierre mensual, consumo de API externa y generación de archivos.*

- [x] **Tarjeta 14: Integración API Externa de Feriados (HttpClientFactory)**
  - **Responsable:** Francesco D'agostino
  - **Capa:** Infrastructure / Application
  - *Descripción:* Crear `IFeriadoService` en Application. Implementar en Infrastructure consumiendo la API pública de feriados de Argentina con `HttpClientFactory`. Registrar en `Program.cs`.

- [x] **Tarjeta 15: Arquitectura de Liquidaciones (Módulo 4)**
  - **Responsable:** Danilo Mercado
  - **Capa:** Application / API
  - *Descripción:* 1. Crear `ILiquidationRepository` y `LiquidationRepository`.
    2. Crear `ILiquidationService` y `LiquidationService` con algoritmo de cálculo cruzando horas trabajadas, valor hora y feriados.
    3. Crear `LiquidationController` con endpoints `POST /api/liquidation/simular` y `POST /api/liquidation/cerrar-mes`.

- [x] **Tarjeta 16: Arquitectura de Reportes (Módulo 5)**
  - **Responsable:** Facundo Nieva
  - **Capa:** Application / API
  - *Descripción:* 1. Crear `IReporteService` y `ReporteService` (generación de PDF y archivo TXT de lote bancario).
    2. Crear `ReportesController` con endpoints `GET /api/reportes/recibos/{id}` y `GET /api/reportes/banco/{id}`.


---

## 🚀 ETAPA 6: Deploy y Puesta en Producción (Día 14)
*Objetivo: Dejar la API en internet lista para la defensa oral ante los profesores.*

- [x] **Tarjeta 17: Provisión de Infraestructura Base en Azure**
  - **Responsable:** Facundo Nieva
  - **Capa:** DevOps
  - *Descripción:* Crear el Resource Group dedicado al TP. Dentro de él, crear el App Service Plan y el App Service (Web App) que va a hostear la API. Este recurso es el destino del deploy de la Tarjeta 20.

- [x] **Tarjeta 18: Base de Datos en Azure**
  - **Responsable:** Facundo Nieva
  - **Capa:** DevOps / BD
  - *Descripción:* Levantar Azure Database for PostgreSQL (Flexible Server) dentro del mismo Resource Group de la Tarjeta 17. Correr las migraciones de EF Core contra la instancia de producción (`dotnet ef database update` con la connection string de Azure).

- [x] **Tarjeta 19: Variables de Entorno y Key Vault**
  - **Responsable:** Danilo Mercado
  - **Capa:** DevOps / API
  - *Descripción:* Configurar como Application Settings del App Service: la `ConnectionString` de la base de la Tarjeta 18 y la `Jwt:Key`. Idealmente, alojar la `Jwt:Key` en un Azure Key Vault y referenciarla desde el App Service (Key Vault reference). Como mínimo aceptable, variable de entorno directa en el App Service.

- [x] **Tarjeta 20: Pipeline de Automatización (CI/CD)**
  - **Responsable:** Francesco D'agostino
  - **Capa:** DevOps (GitHub Actions)
  - *Descripción:* Escribir el workflow `.yml` que, al pushear a `main`, compile el proyecto, publique el artefacto y lo despliegue al App Service de la Tarjeta 17 (vía `azure/webapps-deploy` con publish profile, o `az webapp deploy` con Service Principal). Credenciales como GitHub Secrets. Confirmar al menos una corrida en verde en la pestaña Actions.

- [x] **Tarjeta 21: Validación End-to-End en Producción**
  - **Responsable:** Equipo completo
  - **Capa:** QA
  - *Descripción:* Probar contra la URL pública de Azure: login y generación de JWT, Swagger accesible, CRUD de Workday/Liquidation funcionando contra la base real, y que el consumo de la API de feriados (HolidayService) responda correctamente. Confirmar que el HttpClient de HolidayService está registrado vía `AddHttpClient` en `Program.cs` (HttpClientFactory), no instanciado manualmente..

---

## 🛠️ ETAPA 7: Ajustes del TIF
*Objetivo: Pulir roles, alertas y validaciones antes de la entrega.*

- [x] **Tarjeta 22: Alertas toast unificadas**
  - **Responsable:** Equipo completo
  - **Capa:** Frontend
  - *Descripción:* `ToastProvider` montado en `App.jsx` y reemplazo de los mensajes fijos y del `window.confirm` por toasts y modales. Redirección al login con aviso cuando la sesión vence.

- [x] **Tarjeta 23: Motivo de rechazo e historial de jornadas**
  - **Responsable:** Equipo completo
  - **Capa:** Domain / Application / API / Frontend
  - *Descripción:* `Workday.MotivoRechazo` (migración `AddMotivoRechazoToWorkday`), modal de rechazo con motivo obligatorio, `GET /api/Workday/Historial` para el Admin y visualización del motivo al Empleado.

- [x] **Tarjeta 24: Roles y datos de la empresa**
  - **Responsable:** Equipo completo
  - **Capa:** Application / API / Frontend
  - *Descripción:* El Admin deja de cargar horas propias, edita nombre y CUIT de su empresa y define el valor por hora. El SuperAdmin crea el Admin de cada empresa y ve quién es.

- [x] **Tarjeta 25: Validaciones**
  - **Responsable:** Equipo completo
  - **Capa:** Application / Infrastructure
  - *Descripción:* Usuario y correo únicos, una sola jornada por día, bloqueo de borrado de empresas con datos asociados y baja lógica de empleados con historial.

- [x] **Tarjeta 27: MFA (TOTP) para el SuperAdmin**
  - **Responsable:** Danilo Mercado
  - **Capa:** Domain / Application / Infrastructure / API / Frontend
  - *Descripción:* Campos `MfaSecret` y `MfaEnabled` en `User` (migración `AddMfaDailyLimitAndNotifications`). El login del SuperAdmin entrega un token temporal que solo sirve en `POST /api/auth/mfa/setup` y `POST /api/auth/mfa/verify`; el JWT real se emite recién con el código de 6 dígitos. Secreto cifrado con AES-256-GCM (`Mfa:EncryptionKey`), bloqueo de 5 minutos tras 5 intentos fallidos y pantalla de QR/código en el login.

- [x] **Tarjeta 28: Tope de horas diarias por empresa**
  - **Responsable:** Danilo Mercado
  - **Capa:** Domain / Application / API / Frontend
  - *Descripción:* `Company.DailyHoursLimit` (12 h por defecto). `WorkdayService` rechaza cargas y ediciones que lo superan. El Admin lo edita en Mi empresa (`PUT /api/Company/tope-horas`) y el Empleado lo ve en el formulario de horas.

- [x] **Tarjeta 29: Estadísticas de horas y costos para el Admin**
  - **Responsable:** Danilo Mercado
  - **Capa:** Application / API / Frontend
  - *Descripción:* `GET /api/estadisticas` (mes y año) con horas aprobadas, pendientes y rechazadas, costo estimado, tasa de aprobación y detalle por empleado. Pantalla Estadísticas en el panel del Admin con indicadores, gráfico por día y tabla.

- [x] **Tarjeta 30: Avisos internos para el Admin**
  - **Responsable:** Danilo Mercado
  - **Capa:** Domain / Application / Infrastructure / API / Frontend
  - *Descripción:* Entidad `Notification` filtrada por empresa. Se crea un aviso cuando un empleado carga o modifica una jornada y se marca leído al aprobarla o rechazarla. Campana con contador y etiqueta de avisos nuevos en el panel del Admin. No se envían correos.

- [x] **Tarjeta 31: Pago doble en fines de semana y feriados**
  - **Responsable:** Danilo Mercado
  - **Capa:** Application
  - *Descripción:* `HolidayPayRule` centraliza la regla: sábados, domingos y feriados de la API (excepto los "puente" no laborables) se pagan con un valor hora distinto. La usan la liquidación, la estimación del empleado y el costo de las estadísticas. Cargar horas en un feriado deja de rechazarse.

- [x] **Tarjeta 32: Valor hora de feriado configurable por empresa**
  - **Responsable:** Danilo Mercado
  - **Capa:** Domain / Application / API / Frontend
  - *Descripción:* `Company.HolidayHourlyRate` (nullable, migración `AddHolidayHourlyRateToCompany`). Si es null se paga el doble del valor hora, como hasta ahora. El Admin lo define en Liquidaciones (`PUT /api/Company/valor-hora-feriado`) y puede volver al doble con "Usar el doble".

- [x] **Tarjeta 33: Historial de valores hora**
  - **Responsable:** Danilo Mercado
  - **Capa:** Domain / Application / Infrastructure / API / Frontend
  - *Descripción:* Entidad `RateHistory` (migración `AddRateHistory`, filtrada por empresa). Cada cambio real del valor hora normal o del valor de feriados se guarda con monto nuevo, monto anterior, fecha y usuario. Siempre se guardan montos: si los feriados se pagan el doble, se registra el importe resultante y también se registra cuando cambia porque subió el valor hora normal. Los cambios que no modifican nada o que fallan la validación no se registran. Las migraciones `AddRateHistory` y `AddHolidayBaselineToRateHistory` dejan como valor inicial el vigente de cada empresa. `GET /api/Company/historial-valores` y tabla en Liquidaciones.

- [x] **Tarjeta 34: Rediseño visual con la identidad "Jornada"**
  - **Responsable:** Danilo Mercado
  - **Capa:** Frontend (solo estilo)
  - *Descripción:* Nueva identidad visual sin tocar lógica ni backend. Azul vivo `#2A52F5` como color principal, ámbar `#F2A541` como acento, verde para lo aprobado, fondo con leve tinte frío y tipografía Plus Jakarta Sans. Esquinas redondeadas, tarjetas con elevación suave y menú lateral claro con el ítem activo resaltado. Los tokens están en `src/index.css` (se reasignan los colores de Tailwind que ya usaba la interfaz; el color de marca pasó de `emerald` a `primary`). Logo como componente (`Logo.jsx`, variantes color, negativo y monocromo), favicon con el ícono de la app y pantallas de acceso con panel de marca (`AuthLayout.jsx`). Se verificó el contraste de texto (WCAG AA) en todas las pantallas, en claro y en oscuro.

- [x] **Tarjeta 35: Tema claro y oscuro**
  - **Responsable:** Danilo Mercado
  - **Capa:** Frontend
  - *Descripción:* Botón "Modo oscuro" en el menú lateral y en las pantallas de acceso (`ThemeToggle.jsx`). Arranca con la preferencia del sistema, recuerda la elección en el navegador (`localStorage`, clave `jornada-theme`), la mantiene al cerrar sesión y se aplica antes de dibujar la página para que no parpadee (`features/theme/theme.js` y un script en `index.html`). La paleta oscura está en `src/index.css`.

- [x] **Tarjeta 36: Paginación del historial de jornadas**
  - **Responsable:** Danilo Mercado
  - **Capa:** Frontend
  - *Descripción:* El historial de jornadas del Empleado y el del Admin (aprobadas y rechazadas) muestran 10 filas por página, con "Mostrando 1–10 de N", botones Anterior / Siguiente y números de página (`Pagination.jsx`, `features/pagination/paginate.js`). Los controles no aparecen si hay 10 o menos. El historial del Empleado se ordena de la jornada más nueva a la más vieja, y al registrar una jornada nueva vuelve a la primera página. La paginación es del lado del navegador: no cambia el backend.

- [x] **Tarjeta 37: Ordenar el historial de jornadas por estado**
  - **Responsable:** Danilo Mercado
  - **Capa:** Frontend
  - *Descripción:* Selector "Ordenar" en el historial de jornadas (`StatusSortSelect.jsx`, `features/pagination/sortByStatus.js`). El Empleado puede poner primero las pendientes, las aprobadas o las rechazadas; el Admin, las aprobadas o las rechazadas (las pendientes están en el monitor). Dentro de cada grupo se conserva el orden por fecha, el total no cambia y al ordenar se vuelve a la primera página.

- [x] **Tarjeta 38: Modo oscuro neutro**
  - **Responsable:** Danilo Mercado
  - **Capa:** Frontend (solo estilo)
  - *Descripción:* El tema oscuro dejó el azul marino por un fondo casi negro neutro (un solo fondo para menú, barra superior y página), tarjetas un escalón más claras con línea fina y sin sombra, botón principal invertido (claro con texto oscuro), ítem activo del menú en gris neutro y el color de marca solo en enlaces, foco y datos. Estados en tonos apagados. Criterios tomados del estilo "true-black-flat" de la guía de diseño de apps. El modo claro no cambió. Contraste de texto verificado en ambos temas.

- [ ] **Tarjeta 26: Dominio y base de datos productiva**
  - **Responsable:** Equipo completo
  - **Capa:** DevOps / BD
  - *Descripción:* Pendiente: dominio público y base productiva.

---

## ⚖️ ETAPA 8: Plan legal (recibo de sueldo, licencias, SAC y fichaje)
*Objetivo: adecuar el sistema a la normativa laboral argentina. Detalle de cada fase en `PLAN-LEGAL.md`.*

- [x] **Tarjeta 39: Datos legales y cargos**
  - **Responsable:** Equipo completo
  - **Capa:** Domain / Application / API / Frontend / BD
  - *Descripción:* Datos legales de la empresa y del empleado (CUIL con dígito verificador, ingreso, legajo, obra social) y entidad `Cargo` con valor hora y de feriado. Migración `AddLegalDataCargosAndFrozenRate`.

- [x] **Tarjeta 40: Valor hora congelado en la jornada**
  - **Responsable:** Equipo completo
  - **Capa:** Application / BD
  - *Descripción:* `Workday.ValorHoraAplicado` y `EsFeriado` se fijan al cargar la jornada; migración de datos para las jornadas existentes.

- [x] **Tarjeta 41: Conceptos de liquidación, motor y recibo**
  - **Responsable:** Equipo completo
  - **Capa:** Domain / Application / API / Frontend / BD
  - *Descripción:* `ConceptoLiquidacion` por empresa, `LiquidationEngine` (horas, antigüedad, descuentos, contribuciones) y `ReciboLinea`. Migración `AddConceptosAndRecibo`.

- [x] **Tarjeta 42: Recibo legal en PDF y conformidad**
  - **Responsable:** Equipo completo
  - **Capa:** Application / API / Frontend / BD
  - *Descripción:* PDF del recibo con neto en letras y último depósito de aportes (migración `AddUltimoDepositoAportes`), "Mis recibos" del empleado y conformidad digital.

- [x] **Tarjeta 43: Licencias y vacaciones**
  - **Responsable:** Equipo completo
  - **Capa:** Domain / Application / API / Frontend / BD
  - *Descripción:* Entidad `Licencia`, saldo de vacaciones por antigüedad (art. 150 LCT), pago en el recibo y regla de no pagar dos veces un día con licencia. Migraciones `AddLicencias` y `FreezeValorDiarioLicencia`.

- [x] **Tarjeta 44: Aguinaldo (SAC)**
  - **Responsable:** Equipo completo
  - **Capa:** Application / API / Frontend / BD
  - *Descripción:* `Liquidation.Tipo`, simulación y cierre del SAC semestral (Ley 23.041) y concepto 180. Migración `AddSacTipoLiquidacion`.

- [x] **Tarjeta 45: Fichaje con QR dinámico**
  - **Responsable:** Equipo completo
  - **Capa:** Domain / Application / Infrastructure / API / Frontend / BD
  - *Descripción:* TOTP por empresa (`Company.FichajeSecret` cifrado), `GET /api/Fichaje/qr`, `POST /api/Workday/fichar`, estado `Incompleta`, `Origen`, `HoraEntrada`, `HoraSalida` y `MotivoCorreccion`; Fichador para tablet y `/fichar` para el empleado. Migración `AddFichajeQr`.

- [x] **Tarjeta 46: Seeds, script de producción y documentación del plan legal**
  - **Responsable:** Equipo completo
  - **Capa:** BD / Docs
  - *Descripción:* Seeds de demo con fichajes y jornadas incompletas, `deploy/supabase-migrations.sql` verificado contra una base vacía, READMEs, `deploy/RENDER.md` y `Esquemas/ANEXO-PLAN-LEGAL.md`.
