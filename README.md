# 🏢 Plataforma de Autogestión de Horas y Gestión de Nómina - Backend API

Backend REST desarrollado como Trabajo Práctico Integrador (TPI) para Programación 4. La plataforma permite administrar empresas, usuarios, jornadas laborales, aprobaciones y liquidaciones mensuales de haberes para organizaciones con múltiples perfiles de acceso.

La API utiliza PostgreSQL mediante Entity Framework Core (Npgsql) con enfoque Code First. El despliegue vigente es Docker en Render con la base en Supabase y el front en Vercel (ver `deploy/RENDER.md`); el workflow de Azure del repositorio es el de la entrega original del TPI.

---

## 👥 Integrantes

- 👨‍💻 Danilo Mercado
- 👨‍💻 Francesco D'agostino
- 👨‍💻 Facundo Nieva

---

## 🌐 Despliegue

La API se encuentra desplegada en Azure App Service para la instancia de evaluación docente.

- Dominio público: informado en la entrega del CVG.
- Documentación Swagger: disponible en /swagger.

---

## 🧱 Arquitectura

El proyecto está organizado bajo el patrón Clean Architecture, separando responsabilidades por capas y utilizando inyección de dependencias para desacoplar controladores, servicios, repositorios y persistencia.

### 📦 Capas

- 🧩 PlataformaAutogestion.Domain: entidades del negocio, enumeraciones, excepciones e interfaces de repositorios/servicios de dominio.
- ⚙️ PlataformaAutogestion.Application: lógica de negocio, servicios de aplicación, DTOs, requests y responses.
- 🗄️ PlataformaAutogestion.Infrastructure: implementación de persistencia con Entity Framework Core, repositorios, migraciones, ApplicationDbContext y servicios externos.
- 🌐 PlataformaAutogestion.Api: Web API, controladores, configuración de autenticación JWT, Swagger, middleware de errores e inyección de dependencias.

---

## 🛠️ Stack Tecnológico

- 💻 Lenguaje: C#
- 🌐 Framework: ASP.NET Core Web API
- ⚙️ Runtime: .NET 10
- 🧬 ORM: Entity Framework Core
- 🗄️ Base de datos: PostgreSQL (Npgsql); en producción Supabase
- 🔐 Autenticación: JWT Bearer con roles y claims
- 📘 Documentación y pruebas: Swagger / OpenAPI
- 🚀 CI/CD: GitHub Actions
- ☁️ Cloud: Render (API en Docker) + Supabase (PostgreSQL) + Vercel (front). Entrega original del TPI: Azure App Service

---

## ✨ Funcionalidades Principales

- 🏢 Gestión de empresas por usuario SuperAdmin.
- 👥 Gestión de usuarios por empresa.
- 🔐 Autenticación mediante JWT.
- 📲 Verificación en dos pasos (MFA con TOTP) obligatoria para el SuperAdmin.
- 🛡️ Autorización por roles:
  - SuperAdmin
  - Admin
  - Empleado
- ⏱️ Carga de jornadas laborales y edición mientras estén pendientes.
- 💵 Estimación del sueldo del mes para el Empleado.
- 👥 Alta, edición y baja de empleados por parte del Admin.
- ✅ Aprobación y rechazo de jornadas, con motivo de rechazo obligatorio.
- 🕘 Historial de jornadas aprobadas y rechazadas para el Admin.
- 🏭 Edición de los datos de la empresa, del valor por hora y del tope de horas diarias por parte de su Admin.
- 💵 Las horas trabajadas en fin de semana o feriado se pagan con el valor hora de feriado que define cada empresa (por defecto, el doble del valor hora normal). Lo usan la liquidación, la estimación del empleado y las estadísticas.
- 🔀 El historial de jornadas se puede ordenar por estado (pendientes, aprobadas o rechazadas primero).
- 📑 Historial de jornadas paginado (10 por página) para el Empleado y para el Admin.
- 🌗 Tema claro y oscuro, a elección de cada persona (por defecto sigue al sistema).
- 🧾 Historial de valores hora: cada cambio del valor normal o del valor de feriados queda registrado con fecha, valor anterior y usuario.
- ⛔ Tope de horas diarias por empresa: una jornada que lo supera se rechaza al cargarla o editarla.
- 🔔 Avisos internos para el Admin cuando un empleado carga o modifica una jornada (dentro del sistema, sin correo).
- 📊 Estadísticas mensuales para el Admin: horas aprobadas, pendientes y rechazadas, costo estimado y rendimiento por empleado.
- 🧑‍💼 Alta del Admin de cada empresa por parte del SuperAdmin.
- 🧮 Simulación de liquidaciones.
- 💰 Cierre mensual de liquidaciones.
- 🗑️ Anulación de liquidaciones cerradas.
- 📄 Consulta de detalles de liquidación.
- 📑 Generación de reportes:
  - Recibos PDF.
  - Archivo TXT para lote bancario.
- 🌎 Consumo de API externa de feriados mediante HttpClientFactory.

### ⚖️ Plan legal (Fases 1 a 8)

Adecuación del sistema a la normativa laboral argentina (Ley de Contrato de Trabajo y recibo de sueldo). El detalle de cada fase, la base legal y las limitaciones está en `PLAN-LEGAL.md` y en `Esquemas/ANEXO-PLAN-LEGAL.md`. Para una explicación completa de qué había antes, qué se agregó y corrigió y cómo se probó, ver **`CAMBIOS-PLAN-LEGAL.md`**.

- 🪪 **Datos legales y cargos (F1):** la empresa carga domicilio, actividad, convenio, tipo de empleador y lugar de pago; cada empleado tiene CUIL (con dígito verificador), fecha de ingreso, legajo, obra social y un **cargo**. El valor hora sale del cargo (con valor de feriado propio).
- 🧊 **Valor hora congelado (F2):** cada jornada guarda el valor hora aplicado y si fue feriado o fin de semana al cargarla; cambiar el cargo después no altera lo ya cargado.
- 🧮 **Conceptos y motor de liquidación (F3):** conceptos configurables por empresa (haberes 100/110/120/121, antigüedad 130, descuentos 200-230, contribuciones patronales 300-305). El recibo se guarda renglón por renglón (`DetailLiquidation` y `ReciboLinea`): bruto, no remunerativo, descuentos, contribuciones y neto (bruto menos 17%: 11 + 3 + 3).
- 📄 **Recibo legal en PDF y conformidad (F4):** recibo con datos del empleador y del trabajador, detalle, neto en letras, fecha y período del último depósito de aportes (art. 12 Decreto-Ley 17.250/67) y conformidad digital del empleado.
- 🏖️ **Licencias y vacaciones (F5):** solicitud del empleado, aprobación del Admin, saldo de vacaciones por antigüedad (art. 150 LCT) y pago en el recibo.
- 🎁 **Aguinaldo / SAC (F6):** liquidación semestral (Ley 23.041, Decreto 1078/84) calculada sobre las mensuales cerradas.
- 📲 **Fichaje con QR dinámico (F7):** la empresa muestra en una tablet un QR que rota cada 30 segundos (TOTP con un secreto por empresa, cifrado); el empleado lo escanea con su celular y se registra la entrada o la salida. La carga manual pasa a ser una solicitud de corrección con motivo obligatorio. Las jornadas con entrada sin salida quedan **Incompletas**: no se aprueban ni se liquidan y frenan el cierre del mes hasta resolverlas.

---

## 📌 Reglas de Negocio

- 🏢 Cada usuario pertenece a una empresa, excepto el SuperAdmin.
- 🧑‍💼 Los usuarios Admin gestionan información de su propia empresa.
- ⏱️ Solo el Empleado carga horas; el Admin no carga horas propias, solo aprueba o rechaza las de sus empleados.
- 🚫 No se puede registrar más de una jornada por día (salvo que la anterior haya sido rechazada).
- ⏳ Las jornadas cargadas quedan en estado pendiente hasta ser aprobadas o rechazadas.
- ✏️ El Empleado solo puede editar sus jornadas mientras estén en estado Pendiente.
- 📝 Al rechazar una jornada es obligatorio indicar el motivo (de 3 a 250 caracteres).
- 💲 El valor por hora de la empresa lo define su Admin; el SuperAdmin no lo modifica.
- 🪪 El nombre de usuario y el correo son únicos en todo el sistema.
- 🔒 No se puede eliminar una empresa que tenga datos asociados.
- 🗃️ Un empleado con jornadas o liquidaciones no se borra: se lo da de baja (baja lógica). Deja de aparecer, no puede iniciar sesión y su historial se conserva para que las liquidaciones cerradas sigan cuadrando.
- ✅ Solo las jornadas aprobadas participan en el cierre mensual.
- 📅 Una empresa no puede tener más de una liquidación cerrada para el mismo mes y año.
- 🔁 Para rehacer una liquidación mensual, primero debe anularse la liquidación existente.
- 🔎 Las consultas están filtradas por empresa mediante filtros globales en ApplicationDbContext.
- 🧊 El valor hora de cada jornada se congela al cargarla (el del cargo del empleado ese día; feriados y fines de semana usan el valor de feriado del cargo).
- 🏖️ Un día con licencia pendiente o aprobada no admite jornada (no se paga dos veces); no se cierra un mes con licencias pendientes que lo toquen.
- 📲 Fichaje con QR: una jornada por día; entrada y salida con el mismo QR (la primera fichada es la entrada, la segunda la salida, a partir de 5 minutos); una jornada abierta más de 16 horas queda Incompleta; el mismo QR no se puede usar dos veces con el mismo empleado.
- ✍️ La carga manual de horas exige un motivo (3 a 250 caracteres) y queda pendiente de aprobación; una jornada fichada con QR no se edita.
- 🚧 El Admin no puede aprobar una jornada Incompleta (sí rechazarla); cerrar el mes con Incompletas en el período se frena con un mensaje que nombra empleado y día. La simulación solo advierte.
- 🎁 El SAC se cierra una vez por empresa y semestre, y solo si ya está cerrada la mensual de junio o diciembre.

---

## 🔐 Seguridad

La API utiliza autenticación JWT Bearer. El token incluye claims de identificación, rol e IdCompany, permitiendo controlar el acceso a los endpoints protegidos.

El secret utilizado para firmar los tokens JWT se configura mediante variables de entorno en Azure App Service.

### 📲 MFA del SuperAdmin (TOTP)

El SuperAdmin no recibe el JWT definitivo solo con usuario y contraseña. El login responde con un token temporal (5 minutos, sin rol y con otra audiencia, por lo que la API de negocio lo rechaza) que solo sirve en los endpoints `/api/Auth/mfa/*`:

1. Primer ingreso: `POST /api/Auth/mfa/setup` devuelve la URI `otpauth://` para el QR (Google Authenticator, Microsoft Authenticator, etc.). El MFA queda activo al confirmar el primer código en `mfa/verify`.
2. Ingresos siguientes: `POST /api/Auth/mfa/verify` con el código de 6 dígitos entrega el JWT real.

Medidas adicionales: 5 códigos incorrectos bloquean los intentos del usuario por 5 minutos, y el secreto TOTP se guarda cifrado en la base (AES-256-GCM) con la clave `Mfa__EncryptionKey`. Admin y Empleado no usan MFA.

### 🔑 Variables principales

- AutenticacionService__SecretForKey
- AutenticacionService__Issuer
- AutenticacionService__Audience
- Mfa__EncryptionKey (32 bytes en Base64, por ejemplo `openssl rand -base64 32`). Obligatoria: cifra el secreto MFA y el secreto del QR de fichaje.
- FrontendUrl: URL https pública del front. **Obligatoria para el fichaje**: es la URL que lleva el QR. Si falta, no es https o es localhost, `GET /api/Fichaje/qr` responde 400 y la API loguea un aviso al arrancar. En desarrollo se define en `appsettings.Development.json` (`http://localhost:5173`).
- ConnectionStrings__DefaultConnection, EmailService__* y Cors__AllowedOrigins__N: ver `deploy/RENDER.md`.

### 🌎 Configuración de API externa de feriados

- HolidayApi__BaseUrl
- HolidayApi__TimeoutSeconds

### 📌 Ejemplo

- HolidayApi__BaseUrl=https://api.argentinadatos.com/v1/feriados/
- HolidayApi__TimeoutSeconds=10

---

## 🚀 CI/CD

El repositorio cuenta con una pipeline de GitHub Actions que se ejecuta ante cada push a main.

La pipeline realiza:

1. 📥 Checkout del repositorio.
2. ⚙️ Instalación/configuración de .NET.
3. 🧪 Build de la solución en modo Release.
4. 📦 Publicación del proyecto Web API.
5. 🗂️ Generación de artefacto.
6. 🔐 Login en Azure.
7. 🚀 Deploy automático a Azure App Service.

Workflow:

- .github/workflows/main_plataforma-autogestion-tpi.yml

---

## 🗄️ Persistencia

La persistencia se implementa con Entity Framework Core utilizando el enfoque Code First.

Incluye:

- ApplicationDbContext
- DbSets para entidades principales
- Configuración de relaciones
- Filtros globales por empresa
- Migraciones de EF Core
- Snapshot del modelo

### 📌 Entidades principales

- Company (datos legales, `HorasOrdinariasDia`, `DailyHoursLimit`, `FichajeSecret` cifrado)
- User (CUIL, ingreso, cargo, `UltimoPasoFichaje`)
- Cargo y RateHistory (valor hora e historial de cambios)
- Workday (`ValorHoraAplicado`, `EsFeriado`, `Origen`, `HoraEntrada`, `HoraSalida`, `MotivoCorreccion`; estados Aprobada, Desaprobada, Pendiente, Incompleta)
- ConceptoLiquidacion
- Liquidation (`Tipo`: Mensual o SAC; datos del último depósito de aportes)
- DetailLiquidation (recibo: bruto, descuentos, contribuciones, neto, conformidad) y ReciboLinea
- Licencia

### 🗃️ Migraciones

Hay 17 migraciones de EF Core. **La API no migra la base al arrancar.** En local: `dotnet ef database update -p PlataformaAutogestion.Infrastructure -s PlataformaAutogestion.Api`. En producción (Supabase) se aplica a mano el script idempotente `deploy/supabase-migrations.sql` (un bloque por migración, con backup previo; las instrucciones están en su encabezado y en `deploy/RENDER.md`). Cada migración nueva se agrega también a ese script.

### 🌱 Datos de demostración

Los scripts de `Esquemas/` (`seed-local-demo.sql`, `seed-prod-demo.sql`, `seed-prod-horizonte.sql` y sus `undo-prod-*.sql`) cargan empresas, empleados, jornadas (manuales y fichadas con QR, algunas Incompletas), una liquidación cerrada con recibos, licencias y datos legales de prueba. El del entorno local es idempotente y solo toca empresas cuyo nombre empieza con "Demo ". Los de producción solo agregan datos y no se corren sin revisar.

---

## 🧭 Endpoints Principales

### 🔐 Autenticación

POST /api/Auth/login

POST /api/Auth/mfa/setup (token temporal de configuración, SuperAdmin)

POST /api/Auth/mfa/verify (token temporal, SuperAdmin)

POST /api/Auth/forgot-password (público; envía el mail con el link)

POST /api/Auth/reset-password (público; body: email, token y nueva contraseña)

### 🔔 Avisos del Admin

GET /api/Notification (últimos avisos y cantidad sin leer)

PUT /api/Notification/{id}/leer

PUT /api/Notification/leer-todas

Los avisos se generan al cargar o modificar una jornada y se marcan como leídos solos cuando el Admin la aprueba o rechaza. Se muestran en la campana del panel, que consulta cada 30 segundos.

### 📊 Estadísticas

GET /api/estadisticas?month=10&year=2026 (Admin; sin parámetros usa el mes actual)

Devuelve totales del mes, costo estimado (horas aprobadas por el valor hora actual), tasa de aprobación, el detalle por empleado y la serie diaria de horas.

### 🏢 Empresas

GET /api/Company

POST /api/Company

GET /api/Company/{id}

PUT /api/Company/{id}

DELETE /api/Company/{id}

GET /api/Company/mi-empresa (Admin)

GET /api/Company/historial-valores (Admin; cambios de valor hora, del más nuevo al más viejo)

GET /api/Company/{id}/historial (SuperAdmin; mismo resultado que resumen)

GET /api/Company/{id}/resumen (SuperAdmin; datos de la empresa y cantidad de empleados, jornadas, liquidaciones y avisos)

PUT /api/Company/{id}/estado (SuperAdmin; activa o desactiva la empresa)

PUT /api/Company/{id}/acceso-historial (SuperAdmin; permite al Admin entrar en modo solo lectura si la empresa está desactivada)

GET /api/Company/consulta-historial (Admin; empleados, jornadas, liquidaciones, valores hora y avisos de su empresa, también si está desactivada)

GET /api/Company/tope-horas (Admin, Empleado)

PUT /api/Company/tope-horas (Admin)

PUT /api/Company/mi-empresa (Admin)

### 👥 Usuarios

GET /api/User/Mi Empresa

GET /api/User/me

PUT /api/User/me

POST /api/User (SuperAdmin; crea el Admin de una empresa)

PUT /api/User/{id} (SuperAdmin)

POST /api/User/CrearEmpleado (Admin)

PUT /api/User/empleado/{id} (Admin)

DELETE /api/User/{id} (Admin, SuperAdmin; baja lógica si tiene historial)

### ⏱️ Jornadas

GET /api/Workday/mis-horas

GET /api/Workday/PendientesDeAprobacion (Admin)

GET /api/Workday/Incompletas (Admin; entrada fichada sin salida)

POST /api/Workday/cargar (Empleado; solicitud de corrección: exige `motivoCorreccion`)

POST /api/Workday/fichar (Empleado; body: { "idCompany": 1, "codigo": "123456" }; devuelve Entrada o Salida y la hora)

PUT /api/Workday/{id}/completar (Empleado; body: { "horaSalida": "17:30", "motivoCorreccion": "..." }; completa una Incompleta)

PUT /api/Workday/aprobar/{id} (Admin; no aprueba Incompletas)

PUT /api/Workday/{id} (Empleado, jornada manual pendiente)

PUT /api/Workday/rechazar/{id} (Admin; body: { "motivoRechazo": "..." }; Pendiente o Incompleta)

GET /api/Workday/Historial (Admin)

### 📲 Fichaje con QR

GET /api/Fichaje/qr (Admin; devuelve `{ url, expiraEn, segundosRestantes }`; la empresa sale del token y el secreto nunca se expone)

### 💼 Cargos y conceptos (Admin)

GET /api/Cargo, POST /api/Cargo, PUT /api/Cargo/{id}, PUT /api/Cargo/{id}/estado

GET /api/Concepto, POST /api/Concepto, PUT /api/Concepto/{id}, PUT /api/Concepto/{id}/estado

### 🏖️ Licencias y vacaciones

POST /api/Licencia, GET /api/Licencia/mis-licencias, PUT /api/Licencia/{id}/cancelar, GET /api/Licencia/mi-saldo (Empleado)

GET /api/Licencia, PUT /api/Licencia/{id}/aprobar, PUT /api/Licencia/{id}/rechazar, GET /api/Licencia/saldos, GET /api/Licencia/saldo/{idUser} (Admin)

### 💰 Liquidaciones

POST /api/Liquidation/simular (Admin; advierte si hay jornadas Incompletas del mes)

POST /api/Liquidation/cerrar-mes (Admin; se frena con Incompletas o licencias pendientes del período)

GET /api/Liquidation/cierre-mes

POST /api/Liquidation/sac/simular, POST /api/Liquidation/sac/cerrar, GET /api/Liquidation/sac?anio=&semestre= (aguinaldo)

DELETE /api/Liquidation/{id}

GET /api/DetailLiquidation/mis-liquidaciones, POST /api/DetailLiquidation/{id}/conformidad (Empleado)

GET /api/DetailLiquidation/porLiquidacion/{idLiquidation} (Admin)

### 📑 Reportes

GET /api/reports/recibos/{id} (Admin; PDF de recibos de la liquidación)

GET /api/reports/mi-recibo/{detailId} (Empleado; su recibo en PDF)

GET /api/reports/banco/{id} (Admin; TXT para el lote bancario)

### 🌎 Feriados

GET /api/Holidays/{year}

GET /api/Holidays/check?date=yyyy-MM-dd

---

## 🧪 Ejecución Local

1. Clonar el repositorio.

git clone https://github.com/Francesco-Dagostino/Plataforma-Autogestion.git

2. Restaurar dependencias.

dotnet restore

3. Configurar variables locales o `appsettings.Development.json` (copiar `appsettings.Example.json`; incluye `FrontendUrl` y `Mfa:EncryptionKey`). Ese archivo no se versiona.

3b. Crear la base: `dotnet ef database update -p PlataformaAutogestion.Infrastructure -s PlataformaAutogestion.Api`.

3c. Opcional: cargar datos de demostración con `Esquemas/seed-local-demo.sql` (PostgreSQL local).

3d. Tests: `dotnet test` (219 tests de reglas de liquidación, licencias, SAC, recibo y fichaje).

4. Ejecutar la API.

dotnet run --project PlataformaAutogestion.Api

5. Abrir Swagger.

https://localhost:{puerto}/swagger

---

## ✅ Cumplimiento de Requerimientos del TPI

- [x] 🧱 Proyectos organizados con Clean Architecture.
- [x] 🧩 Entidades de dominio declaradas.
- [x] 🗄️ Repositorios definidos e implementados.
- [x] ⚙️ Servicios definidos e implementados.
- [x] 🔌 Inyección de dependencias configurada en Program.cs.
- [x] 🧬 ApplicationDbContext configurado en infraestructura.
- [x] 📦 Migraciones y snapshot de EF Core presentes.
- [x] 🌐 Controladores definidos con servicios inyectados.
- [x] 🔐 Authentication Controller funcional.
- [x] 🛡️ Autenticación JWT funcional.
- [x] 🗄️ Persistencia operativa en base de datos relacional con EF Core Code First.
- [x] 🧰 Patrón Generic Repository implementado.
- [x] 🚀 Pipeline CI/CD con GitHub Actions hacia Azure.
- [x] 🌎 Consumo de servicio externo mediante HttpClientFactory.
- [x] 🔑 Secret JWT configurado mediante variables de entorno en Azure.

---

## 🚫 Fuera de alcance del plan legal

- Impuesto a las Ganancias, embargos, asignaciones familiares y retenciones judiciales.
- Los porcentajes de contribuciones patronales quedan precargados como referencia y los confirma el contador de cada empresa; no se aplican automáticamente tablas de AFIP/ARCA.
- Licencia por enfermedad del art. 208 LCT (3 a 12 meses, certificado médico), plus vacacional y licencias especiales del convenio; el pago de vacaciones usa una fórmula simplificada (días x valor diario), no el divisor 25 del art. 155.
- Control del período de goce de vacaciones (octubre a abril), fraccionamiento y aviso previo.
- SAC: se calcula sobre el bruto remunerativo de las mensuales cerradas, proporcional por días corridos desde el ingreso; no descuenta inasistencias ni licencias sin goce.
- Fichaje: geolocalización (no se verifica que el celular esté en el local), turnos partidos (una jornada por día), horarios teóricos, tardanzas y descansos; el candado de intentos es en memoria.
- Firma digital con validez legal, libro de sueldos digital y presentación ante ARCA.
