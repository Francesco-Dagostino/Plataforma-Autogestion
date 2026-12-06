# Plan legal: qué se hizo y por qué

Este documento explica, en una sola lectura, todo lo que cambió en la rama `feature/plan-legal` de la plataforma **Jornada** (back .NET y front React): cómo estaba el proyecto antes, qué se agregó, qué se corrigió, cómo se trabajó y se probó, qué no se probó y cómo desplegarlo. Está en la raíz de los dos repositorios (el contenido es el mismo).

Documentos relacionados: `PLAN-LEGAL.md` (plan y notas por fase), `Esquemas/ANEXO-PLAN-LEGAL.md` (texto para el TIF y guion de la defensa), `README.md` y `deploy/RENDER.md` (uso y despliegue).

> Aclaración: esto no reemplaza a un contador ni a un abogado laboralista. Los porcentajes y reglas de cada convenio quedan configurables por empresa.

---

## 1. Cómo estaba el proyecto antes (rama `main`)

Datos tomados de `git diff main...feature/plan-legal` y del código de `main`.

| Tema | Estado en `main` |
| --- | --- |
| Liquidación | Solo **horas × valor hora**. El monto del empleado era la suma de `horas × valor` y nada más: sin bruto, sin descuentos, sin contribuciones, sin neto. |
| Valor hora | Un valor por **empresa** (`Company.ParameterSystem`, más `HolidayHourlyRate` para feriados). Se leía **al liquidar**, así que cambiar el valor hoy alteraba lo que se pagaba por jornadas viejas: no estaba congelado en la jornada. |
| Datos legales | La empresa tenía solo nombre y CUIT. El empleado no tenía CUIL, fecha de ingreso, cargo, legajo ni obra social. No había cargos. |
| Recibo | PDF simple de "Recibo de Sueldo" con período, nombre, "Legajo (Id Usuario)", horas y monto. Sin los datos que pide el art. 140 de la LCT, sin renglones, sin neto en letras, sin último depósito de aportes y sin conformidad del empleado. |
| Conceptos | No existían. Nada configurable: ni antigüedad, ni descuentos, ni contribuciones patronales, ni horas extra. |
| Licencias, vacaciones, aguinaldo | No existían. |
| Fichaje | No existía. El empleado cargaba sus horas a mano, sin motivo, y el Admin aprobaba. No había forma de contrastar las horas declaradas. |
| Seguridad de reportes | `GET /api/reports/recibos/{id}` y `banco/{id}` recibían el id de la liquidación y el servicio no validaba la empresa del token: dependían de los filtros globales de EF. |
| Simulación de sueldo | Endpoint de simulación de sueldo (`GET /api/Liquidation/empleado/{userId}/simular`) sin uso en el front y accesible al empleado: le mostraba un monto estimado antes del cierre (contradice la regla de que el empleado ve solo horas hasta el recibo oficial). Eliminado en la Fase 4. |
| Pruebas automáticas | El proyecto de tests **no existía** en `main`. |
| Migraciones | 10 (hasta `AddCompanyHistoryAccess`). |
| Producción | La API no migra la base al arrancar y el script de producción cubría solo esas 10 migraciones. |

---

## 2. Qué se agregó, fase por fase

Resumen de las ocho fases. Base legal entre paréntesis. El detalle fino de cada una (decisiones, límites) está en los bloques "Implementado y limitaciones" de `PLAN-LEGAL.md`.

| Fase | Qué se hizo | Migración | Base legal |
| --- | --- | --- | --- |
| **1. Datos legales y cargos** | Empresa: domicilio, actividad, convenio colectivo, tipo de empleador, lugar de pago, horas ordinarias por día. Empleado: CUIL con dígito verificador, fecha de ingreso, legajo, obra social, cargo, modalidad (jornalizado). Entidad **Cargo** (valor hora y valor de feriado; ABM del Admin; el empleado se da de alta con un cargo). | `AddLegalDataCargosAndFrozenRate` | Art. 140 LCT (contenido del recibo) |
| **2. Valor hora congelado** | Cada jornada guarda `ValorHoraAplicado` y `EsFeriado` al cargarse, con el valor del cargo de ese día. El historial de valores (`RateHistory`) apunta al cargo. Los campos viejos de la empresa quedan solo como origen de la migración de datos de las jornadas anteriores. | (misma) | Principio de no recalcular hacia atrás |
| **3. Conceptos y motor de liquidación** | **Conceptos** configurables por empresa (haberes: 100 horas, 110 feriado y fin de semana, 120/121 extras, 130 antigüedad; descuentos 200-230; contribuciones patronales 300-305). **Motor** (`LiquidationEngine`): suma horas con el valor congelado, antigüedad, descuentos y contribuciones sobre la base con tope y mínimo configurables. El recibo se guarda renglón por renglón (`ReciboLinea`: base, porcentaje e importe) y **no referencia al concepto**, así que editar un concepto no cambia lo ya liquidado. Neto = bruto − descuentos. | `AddConceptosAndRecibo` | Aportes del trabajador 11% jubilación (Ley 24.241), 3% PAMI (Ley 19.032) y 3% obra social (Ley 23.660): **neto = bruto − 17%**. Contribución patronal de obra social 6% |
| **4. Recibo legal en PDF** | Recibo con datos del empleador y del trabajador, período, haberes y descuentos, contribuciones (informativo), neto en números y **en letras**, fecha de pago, **fecha, período y banco del último depósito de aportes** (los carga el Admin al cerrar) y **conformidad digital** del empleado. "Mis recibos" para el empleado (solo los cerrados). Se quitó la simulación de sueldo del lado del empleado. | `AddUltimoDepositoAportes` | Art. 140 LCT; art. 12 del Decreto-Ley 17.250/67 |
| **5. Licencias y vacaciones** | Entidad **Licencia** (vacaciones, enfermedad, estudio, otra): el empleado solicita y cancela, el Admin aprueba o rechaza (con motivo). **Saldo de vacaciones** por antigüedad: 14, 21, 28 o 35 días. Pago en el recibo (conceptos 140/150/160). Regla de **no pagar dos veces**: un día con licencia pendiente o aprobada no admite jornada, ni una jornada admite licencia. El cierre del mes se frena con licencias pendientes. | `AddLicencias`, `FreezeValorDiarioLicencia` | Art. 150 LCT (días por antigüedad); art. 153 (menos de 6 meses: 1 día cada 20 trabajados); art. 155 (pago) |
| **6. Aguinaldo (SAC)** | Liquidación semestral: **50% de la mayor remuneración mensual** del semestre (bruto remunerativo de las mensuales cerradas), proporcional si ingresó durante el semestre, con los mismos descuentos y contribuciones. Simular, cerrar y anular; solo se cierra si ya está cerrada la mensual de junio o diciembre. Concepto 180. | `AddSacTipoLiquidacion` | Ley 23.041 y Decreto 1078/84 |
| **7. Fichaje con QR dinámico** | Ver 2.1. | `AddFichajeQr` | (control del empleador) |
| **8. Seeds, script de producción y documentación** | Datos de demo coherentes con el modelo final (jornadas fichadas con QR, incompletas, motivos), `deploy/supabase-migrations.sql` verificado contra una base real, READMEs, `deploy/RENDER.md`, anexo para el TIF. | no tiene | — |

### 2.1 Fichaje con QR (Fase 7) en detalle

- **QR rotativo.** La empresa abre `/admin/fichador` en una tablet. El QR cambia cada 30 segundos: es un **TOTP** (el mismo esquema que el MFA del SuperAdmin) con un secreto propio de cada empresa, guardado **cifrado** (AES-256-GCM) y nunca expuesto por la API. El QR contiene un link al front: `{FrontendUrl}/fichar?c={empresa}&t={código}`.
- **El empleado** lo escanea con la cámara nativa del celular, entra con su cuenta (si no tenía sesión, el login lo devuelve a `/fichar` con los mismos parámetros) y el servidor registra la entrada o la salida con **su** reloj.
- **Reglas.** Código vigente con tolerancia de un paso de 30 s hacia cada lado; el QR tiene que ser de la empresa del empleado; un mismo QR no se puede usar dos veces (anti-reutilización **atómica** en la base); un código **vencido** se avisa sin contar como intento y 5 códigos inválidos seguidos bloquean al empleado 5 minutos; una segunda fichada a menos de 5 minutos no cierra la jornada (doble escaneo). Una jornada abierta de más de 16 horas queda **Incompleta**.
- **Estados.** La entrada crea una jornada **Incompleta** (valor hora y feriado congelados, hora de Argentina guardada en UTC); la salida calcula las horas (2 decimales) y la deja **Pendiente** de aprobación. Los turnos que cruzan la medianoche cierran la misma jornada.
- **Carga manual = solicitud de corrección.** Sigue existiendo, pero exige un **motivo** (3 a 250 caracteres) y el Admin ve el origen (QR o manual), las horas de entrada y salida y el motivo al aprobar. Una jornada fichada con QR no se edita. El empleado puede **completar** una Incompleta con la hora de salida y un motivo; el Admin **no puede aprobar** una Incompleta (sí rechazarla).
- **Liquidación.** Las Incompletas no se liquidan: la simulación advierte y el cierre del mes se frena con un mensaje que nombra empleado y día.
- **Endpoints nuevos.** `GET /api/Fichaje/qr` (Admin), `POST /api/Workday/fichar`, `PUT /api/Workday/{id}/completar`, `GET /api/Workday/Incompletas` (Admin).
- **Pantallas nuevas.** Fichador del Admin (QR, cuenta regresiva con los segundos del servidor, tolera cortes de red), `/fichar` del empleado, y columnas de origen, horario y motivo en "Mis horas" y en Aprobaciones.

### 2.2 Endpoints y pantallas nuevos del plan legal

| Área | Endpoints | Pantallas |
| --- | --- | --- |
| Cargos | `GET/POST /api/Cargo`, `PUT /api/Cargo/{id}`, `PUT /api/Cargo/{id}/estado` | Admin: Cargos; alta de empleado con cargo y datos legales |
| Conceptos | `GET/POST /api/Concepto`, `PUT /api/Concepto/{id}`, `PUT /api/Concepto/{id}/estado` | Admin: Conceptos |
| Empresa | `PUT /api/Company/mi-empresa` con datos legales | Admin: Mi empresa |
| Recibos | `GET /api/reports/mi-recibo/{detailId}`, `GET /api/DetailLiquidation/mis-liquidaciones`, `POST /api/DetailLiquidation/{id}/conformidad`, `GET /api/DetailLiquidation/porLiquidacion/{id}` | Empleado: Mis recibos; Admin: tabla de recibos con renglones |
| Licencias | `POST/GET /api/Licencia/...` (empleado: solicitar, `mis-licencias`, `cancelar`, `mi-saldo`; Admin: listar, `aprobar`, `rechazar`, `saldos`, `saldo/{idUser}`) | Empleado: Mis licencias; Admin: Licencias |
| SAC | `POST /api/Liquidation/sac/simular`, `sac/cerrar`, `GET sac` | Admin: Liquidaciones, modo Aguinaldo |
| Fichaje | ver 2.1 | Fichador, `/fichar`, Mis horas, Aprobaciones |

### 2.3 Cambios de base de datos

Siete migraciones nuevas, todas **aditivas** (columnas con valor por defecto o nulas, tablas nuevas; no se borra ni se renombra nada): `AddLegalDataCargosAndFrozenRate`, `AddConceptosAndRecibo`, `AddUltimoDepositoAportes`, `AddLicencias`, `FreezeValorDiarioLicencia`, `AddSacTipoLiquidacion`, `AddFichajeQr`. Las jornadas existentes pasan a `Origen = Manual` con horas nulas y su valor hora se completa con el historial.

---

## 3. Qué se corrigió

### 3.1 Problemas del proyecto original

| Problema | Antes | Arreglo |
| --- | --- | --- |
| Reportes sin control de empresa | El servicio buscaba por id de liquidación sin validar la empresa del token | La empresa sale del **token**; una liquidación ajena responde 404. Probado entre dos empresas |
| Simulación de sueldo accesible al empleado | Endpoint de simulación de sueldo sin uso en el front y accesible al empleado: le mostraba un monto estimado antes del cierre (contradice la regla de que el empleado ve solo horas hasta el recibo oficial) | Eliminado en la Fase 4: el empleado ve solo horas y, después del cierre, su recibo oficial |
| Pago con valor actual | Cambiar el valor hora cambiaba lo pagado por jornadas viejas | Valor hora congelado en cada jornada |
| Monto sin neto ni aportes | El "sueldo" era horas × valor | Bruto, descuentos, contribuciones y neto reales, con recibo legal |
| Sin pruebas | No había proyecto de tests | 219 tests (sección 4) |

### 3.2 Hallazgos de las auditorías de cada fase

Cada fase pasó por una auditoría de Fran antes de darla por buena. Los hallazgos de las fases 1 a 3 no quedaron registrados con este nivel de detalle (ver los commits de esas fases y `PLAN-LEGAL.md`). Los de las fases 4 a 8 son estos:

| Fase | Hallazgo | Arreglo |
| --- | --- | --- |
| 4 | `FechaPago` era opcional al cerrar el mes | Ahora es obligatoria junto con los datos del último depósito de aportes |
| 4 | Un `UPDATE` de los seeds no tenía ningún efecto | Corregido |
| 4 | Se podía anular una liquidación cuyos empleados ya habían dado conformidad | Se bloquea con un mensaje claro |
| 4 | Endpoint de simulación de sueldo sin uso en el front y accesible al empleado | Eliminado |
| 4 | Columna "No remunerativo" del recibo | El recibo muestra los conceptos no remunerativos en su propia columna y no los suma al bruto |
| 4 | `DateTime.Now` en el PDF (dependía de la zona horaria del servidor) | Fecha en UTC mostrada en hora de Argentina |
| 4 | Tests débiles | Tests que verifican renglones, neto = bruto − 17% y neto en letras sobre el servicio real |
| 4 | Los reportes del Admin (recibos y lote bancario) no validaban la empresa del token | La empresa sale del token; una liquidación ajena responde 404 |
| 5 | Doble pago: una licencia y una jornada el mismo día | Un día con licencia no admite jornada y una jornada no admite licencia (carga, edición, aprobación y cierre) |
| 5 | El valor de la licencia no estaba congelado | `ValorDiarioAplicado` al aprobar, con migración de datos para las existentes |
| 5 | Errores 500 al borrar una empresa | Una empresa sin usuarios ni datos se borra junto con sus conceptos precargados (antes la clave foránea de Conceptos daba 500); si tiene usuarios, jornadas, liquidaciones, recibos, cargos o historial de valores responde 400 "No se puede eliminar una empresa que tiene usuarios o datos asociados" |
| 5 | Scripts `undo` de los seeds incompletos | Los `undo-prod-*.sql` ahora borran primero los renglones de recibo (`ReciboLineas`) y las licencias de los usuarios demo, que antes hacían fallar el borrado de `Details` y de `Users` por clave foránea |
| 5 | Colisión de códigos de concepto (140, 150, 160) con conceptos propios de una empresa | Guarda en la migración: el concepto propio pasa a código +9000 |
| 5 | Se podía cerrar el mes con licencias pendientes | El cierre se frena con un mensaje que las nombra |
| 5 | Valores de enums sin validar | El tipo de licencia, el tipo y la base de cálculo de los conceptos y el rol de usuario se validan con `[EnumDataType]`: un valor fuera del enum responde 400. (El tipo de licencia se validó en la Fase 5; los de conceptos y rol se completaron en las pruebas finales.) |
| 5 | Tests de casos borde | Tests de días por antigüedad en los bordes (5, 10 y 20 años), art. 153 (1 día cada 20 jornadas), vacaciones que cruzan de año, licencia que cruza de mes (solo se pagan los días del mes), saldo que no baja de cero, aprobar en un mes ya liquidado, licencia contra jornada y aislamiento entre empresas |
| 6 | Tope y mínimo de aportes del SAC no se escalaban | Se aplican ×50% y proporcionales al SAC |
| 6 | Neto negativo y conceptos de monto fijo en el SAC | Los de monto fijo no se aplican al SAC y un neto negativo frena el cálculo con un mensaje |
| 6 | Empleados dados de baja | SAC proporcional hasta el último mes liquidado, con advertencia |
| 6 | Se podía cerrar una mensual después de cerrar el SAC | Se frena: hay que anular el SAC, cerrar el mes y volver a cerrar el SAC |
| 6 | El tipo de liquidación (mensual o SAC) no se veía en el historial | El historial de la empresa (`GET /api/Company/consulta-historial` y la pantalla de solo lectura del Admin) muestra la columna Tipo ("Mensual" o "Aguinaldo (SAC)") y los recibos del SAC aparecen como "SAC · período" y sin horas |
| 6 | Un test que solo probaba un fake | Reescrito sobre la lógica real |
| 7 | Un doble escaneo cerraba la jornada con ~0 horas | Una segunda fichada a menos de 5 minutos se rechaza ("Ya registraste tu entrada a las HH:mm") sin cerrar la jornada ni gastar el QR |
| 7 | El Fichador dependía del reloj de la tablet | La API devuelve `segundosRestantes` con el reloj del servidor; el front arma cuenta regresiva y refresco con eso |
| 7 | `FrontendUrl` con valor por defecto `localhost` | Se quitó el valor por defecto: fuera de Development, si falta, es http o es localhost, el QR responde 400 con un mensaje claro y la API deja un aviso al arrancar (no se corta el arranque). `localhost` pasó a `appsettings.Development.json` |
| 7 | Un QR vencido sumaba al bloqueo por intentos | Se distingue válido / vencido / inválido; solo el inválido cuenta |
| 7 | El anti-reutilización no era atómico y la entidad "tracked" podía pisar el paso guardado por otro pedido | `UPDATE` condicionado en la base (`TryAvanzarPasoFichajeAsync`) y se dejó de escribir el paso sobre la entidad |
| 7 | Polling cada 1 s, modal de rechazo mostraba "0 h" en una Incompleta, fakes de tests sin filtros | Refresco programado al vencer, texto "Entrada HH:mm · sin salida", fakes con los filtros reales |
| 7 | El anti-reutilización del QR necesitó **dos rondas** de auditoría | Primero se hizo atómico en la base y después se dejó de escribir el paso sobre la entidad "tracked" |
| 8 | Cita del decreto del SAC (1078/93) | Corregida a **Decreto 1078/84** en código, plan, README y anexo |
| 8 | Guion de la defensa con un paso poco realista; endpoints del README que no existían; puerto de ejemplo del front | Guion corregido y verificado contra los mensajes reales; README verificado ruta por ruta contra los controladores; `VITE_API_URL` de ejemplo con el puerto real (5201) |
| 8 | Los seeds podían convertir en Incompleta una jornada de un mes ya liquidado | El bloque de fichaje de los tres seeds no toca meses con liquidación mensual cerrada |

### 3.3 Bugs encontrados en las pruebas de punta a punta (esta ronda)

Cada uno tiene su corrección y un test automático (salvo los marcados).

| # | Antes | Causa | Arreglo | Archivos |
| --- | --- | --- | --- | --- |
| 1 | `POST /api/Auth/forgot-password` respondía "El correo no se encuentra registrado" para un mail desconocido y 200 para uno real | Endpoint **público** que revelaba qué correos tienen cuenta (enumeración de usuarios): por el mensaje, por el tiempo de respuesta (el registrado esperaba al proveedor de correo) y por el error si el proveedor fallaba (solo para registrados) | Responde siempre lo mismo ("Si el correo está registrado, te enviamos un link para restablecer la contraseña"), también para usuarios dados de baja y empresas desactivadas. El correo **se encola** (`EmailQueue`, cola en memoria acotada a 100) y lo envía un `BackgroundService` (`EmailQueueWorker`): el pedido no espera al proveedor y un fallo se registra sin el link y no mata al worker. Además el pedido tarda al menos 1,5 s siempre. Límite de **5 pedidos cada 15 minutos por IP** (429 con mensaje en español; no se aplica al login); detrás del proxy de Render se usa `X-Forwarded-For` (solo con `RENDER=true`) para que cada usuario tenga su cupo. **Limitación:** si la API se reinicia con correos en cola, se pierden (el usuario vuelve a pedirlo) | `AuthService.cs`, `EmailQueue.cs`, `EmailQueueWorker.cs`, `IEmailQueue.cs`, `AuthController.cs`, `Program.cs`, `ForgotPasswordPage.jsx` (front). Tests: `ForgotPasswordTests`, `EmailQueueWorkerTests` |
| 2 | El link de recuperación (con el token) se escribía en la consola del servidor en cualquier ambiente | `Console.WriteLine` de depuración. En Render quedaría en los logs: quien los vea podría tomar la cuenta | Solo se escribe en Development | `AuthService.cs` |
| 3 | El nombre del empleado entraba sin escapar en el HTML del mail | Interpolación directa | `HtmlEncode` | `AuthService.cs` |
| 4 | Se podían crear (y editar hacia) dos empresas con el mismo CUIT | No había validación ni índice único | Validación al crear y al cambiar el CUIT (SuperAdmin y "Mi empresa"): "Ya existe una empresa con ese CUIT". **Solo se valida si el CUIT cambia**: una empresa que ya compartía CUIT con otra (datos viejos) puede seguir editando su nombre | `CompanyService.cs`, `ICompanyRepository`, `CompanyRepository.cs`. Tests: `E2eBugFixTests` |
| 5 | La carga manual aceptaba jornadas de **0 horas** (el formulario del front exigía mínimo 0,5, la API no) | Rango `0 a 24` | Mínimo 0,5 en la API (anotación y servicio, alta y edición) | `WorkdayCreateRequest.cs`, `WorkdayService.cs`. Tests |
| 6 | La carga manual aceptaba horas de un **día futuro** (se probó una de 2031) y después se liquidaban | Sin validación | Se rechaza un día posterior al de hoy en Argentina (no el de UTC: a las 22:30 del martes en Argentina ya es miércoles en UTC) | `WorkdayService.cs`. Tests |
| 7 | La simulación del mes no avisaba de las jornadas **Pendientes** que quedaban afuera | Solo contaba las aprobadas, sin aviso | Advertencia con empleado y día ("no se liquidan: aprobalas o rechazalas antes de cerrar"). El cierre no se frena (regla documentada: solo cuentan las aprobadas) | `LiquidationService.cs`. Test |
| 8 | (Detectado al probar el arreglo 5) la API devolvía **500** al validar horas | Un `Range(typeof(decimal), "0.5", ...)` interpreta el texto con la cultura del servidor: con cultura regional española "0.5" no es un decimal | Rango numérico (`Range(0.5, 24)`). Son tres atributos de entidades con texto decimal: `Cargo.ValorHora`, `Cargo.ValorHoraFeriado` y `Company.DailyHoursLimit` (más el de las horas de la carga manual). Ahora hay un test de cultura (es-AR, en-US y fr-FR, sin paralelismo) que valida estos objetos sin lanzar | `WorkdayCreateRequest.cs`, `Domain/Entities/Cargo.cs`, `Company.cs`. Tests: `CultureTests` |

**Observaciones que no se tocaron** (decisión o fuera de alcance; conviene saberlas):

- El archivo TXT del lote bancario usa un CBU de relleno (`0000…` más el id del usuario): el sistema no guarda CBU. Hay que cargarlo a mano antes de usar el archivo en un banco.
- Un SuperAdmin puede crear otro SuperAdmin desde `POST /api/User` (el nuevo entra con el flujo de MFA obligatorio).
- `PasswordHasher.Verify` acepta contraseñas guardadas en texto plano (compatibilidad con datos viejos): migración progresiva: las claves heredadas en texto plano se re-hashean al primer login correcto. Para quitar el fallback, verificar en Supabase con `SELECT count(*) FROM "Users" WHERE "Password" NOT LIKE 'PBKDF2$SHA256$%';` (si da 0, ya se puede quitar).
- No hay índice único de CUIT en la base (la regla está en el servicio).
- EF avisa de un filtro global sobre `User` que afecta a `PasswordResetToken` (advertencia preexistente, sin efecto observado).

---

## 4. Cómo se trabajó y cómo se probó

**Método.** Cada fase tuvo dos pasos: desarrollo (código, migración, pruebas, nota en `PLAN-LEGAL.md`) y **auditoría** independiente (Fran) con cambios requeridos hasta aprobarla. Sin commit ni push hasta la auditoría; el merge lo hace Dani.

**Pruebas automáticas.** **219 tests** xUnit en el proyecto `PlataformaAutogestion.Tests` (en `main` no había ninguno): motor de liquidación y recibo, feriados y fines de semana, licencias y vacaciones, SAC, valor hora congelado, regla de no pagar dos veces, fichaje (entrada, salida, cruce de medianoche, jornada abierta de más de 16 horas, código inválido, de otra empresa, vencido, reutilización, tolerancia de ±1 paso, bloqueo por intentos, doble escaneo, carrera de pedidos, choque con licencia, completar), carga manual sin motivo, cierre frenado por Incompletas y **no** frenado por pendientes, CUIT duplicado (y solo validado si cambia), horas mínimas y día futuro, validaciones decimales con distintas culturas, "olvidé mi contraseña" (solo el correo registrado se encola; desconocido, usuario o empresa inactivos no), la cola de correos (el worker envía, un proveedor que falla no lo mata, la cola llena descarta sin lanzar) y la validación de enums fuera de rango (tipo y base de cálculo de conceptos, rol). Front: `npm run build` y `npm run lint` (7 problemas preexistentes, ninguno nuevo).

**Pruebas de punta a punta (se hicieron para este documento).** Se levantó un PostgreSQL 16 **descartable** en Docker (no se tocó la base local ni la de producción), se aplicaron las 17 migraciones con `dotnet ef database update`, se cargó `seed-local-demo.sql`, se arrancó la API real con variables de entorno de prueba y se recorrieron los flujos con scripts HTTP (unas **280 verificaciones**) y con un navegador automatizado (Chromium con Playwright) contra el front en `npm run dev`:

| Área | Qué se probó (resultado) |
| --- | --- |
| Acceso y seguridad | Login correcto e incorrecto; todos los endpoints de Admin sin token (401) y con token de empleado (401/403); el Admin no ficha ni carga horas; **IDOR entre empresas** (aprobar, rechazar, editar cargos y conceptos, empleados, licencias, saldos, liquidaciones, PDF, TXT, SAC, recibos y conformidad ajenos) → siempre 403/404; ninguna respuesta expone hashes de clave; alta de empleado con cargo de otra empresa rechazada; SuperAdmin con MFA (TOTP real calculado por el script): token temporal que no sirve en la API de negocio, código incorrecto y reutilizado rechazados |
| Cargos y conceptos | Alta, edición, estado, duplicados, valores inválidos, concepto de sistema protegido; cambiar el cargo no altera el valor congelado de las jornadas |
| Empleados | Alta con datos legales; CUIL inválido o repetido, usuario repetido, sin cargo; baja lógica (no puede entrar) |
| Jornadas manuales | Con y sin motivo, motivo corto, mismo día dos veces, sobre el tope diario, más de 24 h, edición, aprobar y rechazar, volver a cargar tras un rechazo, historial y pendientes |
| Fichaje | QR del Admin (sin secreto en la respuesta, secreto cifrado en la base); QR de otra empresa; código mal formado; entrada; **mismo QR dos veces**; **doble escaneo**; salida (con el reloj movido en la base 8 horas); Incompletas (listado, no se aprueban, no están en pendientes ni historial); completar con y sin motivo, hora inválida, jornada ajena; **8 pedidos simultáneos con el mismo QR → una sola jornada**; bloqueo tras 5 códigos inválidos; choque con licencia (el QR no se gasta) |
| Licencias | Solicitar, superposición, desde > hasta, saldo insuficiente, choque con una jornada, aprobar, rechazar sin motivo, cancelar, saldo del empleado y del Admin |
| Liquidación mensual | Octubre (del seed) y noviembre: simular con advertencias, **cierre frenado** por Incompletas y por licencias pendientes, cierre correcto, **bruto − 17% = neto** en todos los recibos y total = suma de netos, anular (bloqueada con conformidad dada; permitida sin ella), volver a cerrar |
| Recibos | PDF generado y leído (texto): datos del empleador y del trabajador, renglones, neto, **neto en letras**, último depósito; TXT bancario; recibo propio del empleado; conformidad; recibo y conformidad ajenos rechazados |
| SAC | Semestre sin mensuales y semestre inválido rechazados; simular y cerrar el 2.º semestre con diciembre cerrado: bruto = 50% de la mejor remuneración y neto = bruto − 17%; duplicado rechazado; no se anula diciembre con el SAC cerrado; anular en orden |
| Otros | Estadísticas (incluido mes inválido), avisos, mi empresa, tope de horas, feriados (API externa), forgot-password (desconocido vs. registrado: mismo código y mismo mensaje; **12 mediciones de cada uno: 1511,9 ms vs. 1511,6 ms de media, diferencia de 0,3 ms**, con el correo encolado y enviado por el worker; el 6.º pedido de la misma IP → 429, otra IP tiene su cupo, el login no tiene límite), empresa con CUIT repetido de datos viejos (editar el nombre funciona, cambiar al CUIT de otra falla) |
| Front (Chromium) | `/fichar` sin sesión → login → vuelve a `/fichar` y muestra "Entrada registrada"; el código se saca de la URL (recargar no reenvía); mismo QR → "Ese QR ya lo usaste"; parámetros inválidos; formulario manual que no se envía sin motivo; completar una Incompleta; Fichador: QR dibujado, cuenta regresiva que avanza, renovación a los 30 s, **corte de red** (aviso y recuperación sola); todas las pantallas de empleado y de Admin sin errores 5xx ni de consola; un empleado no entra a rutas de Admin |

**Qué NO se probó.**

- Envío real de correos (SMTP/Brevo) ni el ciclo completo de recuperación de contraseña con el link.
- Que en Render el rate limit no se pueda saltear falseando `X-Forwarded-For`: después del deploy, mandar 6 pedidos a forgot-password con `-H "X-Forwarded-For: <valor distinto cada vez>"`; el 6.º debe dar 429. Si no, usar el header propio del proxy de Render como clave del límite.
- La cola de correos con el proveedor real (Brevo): en las pruebas el servicio de correo simula el envío; tampoco se probó el reinicio de la API con correos en cola (se pierden).
- Escaneo con un celular real y una cámara real (el QR se generó y se verificó con el código, no se leyó con un teléfono).
- El despliegue en Render, Supabase y Vercel (el script de producción se verificó contra PostgreSQL 16 en Docker, no contra Supabase).
- El PDF en un visor (se verificó su texto, no su aspecto), el modo oscuro y otros navegadores o tamaños de pantalla (solo Chromium de escritorio).
- Las pantallas del SuperAdmin en el front (sí su API) y la autenticación con una app real de MFA.
- Cargas altas o muchos usuarios: solo 8 pedidos simultáneos.
- Los turnos que cruzan la medianoche y las jornadas abiertas de más de 16 horas se cubren con tests y con el reloj movido en la base, no con tiempo real.
- Los seeds de producción no se corrieron enteros; solo su bloque de fichaje se probó (extraído) sobre una base descartable.

---

## 5. Cómo desplegar

Orden recomendado. La API **no migra la base al arrancar**.

1. **Backup** de la base en Supabase (Database → Backups) antes de tocar nada.
2. **Script de migraciones.** Pegar `deploy/supabase-migrations.sql` completo en el SQL Editor de Supabase y ejecutarlo con el rol postgres. Es **idempotente** (un bloque por migración, que se saltea si ya está en `__EFMigrationsHistory`): se puede correr dos veces. Habilita RLS en todas las tablas. Verificado: sobre una base vacía y sobre una ya migrada hasta la décima migración el esquema final es idéntico al de `dotnet ef database update`.
3. **Variables en Render** (ver `deploy/RENDER.md`): `ConnectionStrings__DefaultConnection`, `AutenticacionService__SecretForKey`, `Mfa__EncryptionKey` (32 bytes en Base64; si se cambia hay que poner en NULL `Companys.FichajeSecret` y reconfigurar el MFA) y **`FrontendUrl`** (URL https pública del front, sin barra final: **obligatoria para el fichaje**). El script va **antes** de desplegar la API nueva, que espera las columnas nuevas.
4. **Front en Vercel** con `VITE_API_URL` apuntando a la API (con `/api`).
5. **Verificación** (guion en `RENDER.md`): `/health`; login; entrar como Admin a `/admin/fichador` (genera el secreto de la empresa); escanear el QR con un celular logueado como empleado; cerrar un mes de prueba y bajar un recibo.
6. **Merge** de `feature/plan-legal` a `main` en los dos repos, una vez auditado.

Los datos de demostración (`Esquemas/seed-*.sql`) son opcionales y los seeds de producción solo agregan datos; no se corren sin revisarlos.

---

## 6. Limitaciones y fuera de alcance

Declaradas a propósito:

- **No se calcula** Impuesto a las Ganancias, embargos, asignaciones familiares, F.931 ni Libro de Sueldos Digital.
- **Porcentajes a confirmar con el contador:** contribuciones patronales (SIPA, PAMI, Fondo Nacional de Empleo, asignaciones familiares y ART) y cuota sindical vienen **sin porcentaje e inactivas**; solo la contribución de obra social (6%) viene activa. La antigüedad del 1% por año es un ejemplo a confirmar con el convenio.
- **Horas extra:** no se controlan el máximo de 30 h por mes y 200 por año, el tope semanal de 48 h ni la regla del sábado después de las 13 h.
- **Vacaciones y licencias:** pago simplificado (días × valor diario), no el promedio con divisor 25 del art. 155; no se controlan el período de goce, el fraccionamiento, el aviso previo, la licencia por enfermedad del art. 208 ni las licencias especiales del convenio.
- **SAC:** proporcional por días corridos desde el ingreso; no descuenta inasistencias ni licencias sin goce; para empleados dados de baja es una aproximación (no hay fecha de egreso).
- **Recibo:** conviene revisar el modelo oficial vigente antes de usarlo en una empresa real; la conformidad digital es un registro del sistema, no una firma con validez legal.
- **Fichaje:** no hay geolocalización (quien tenga el link del QR podría fichar desde otro lado durante ~90 segundos: el control es el QR rotativo más la aprobación del Admin), no hay turnos partidos (una jornada por día), ni horarios teóricos, tardanzas o descansos. El bloqueo por intentos es en memoria (se pierde al reiniciar y no se comparte entre instancias).
- Las observaciones de la sección 3.3 (CBU del TXT bancario, SuperAdmin que crea SuperAdmin, contraseñas en texto plano heredadas, CUIT sin índice único).
