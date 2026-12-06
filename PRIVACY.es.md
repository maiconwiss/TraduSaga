[PT](PRIVACY.md) | [EN](PRIVACY.en.md) | [ES](PRIVACY.es.md)

# Política de privacidad — TraduSaga

**Estado:** borrador basado en una inspección estática del código del checkout `main` el 2026-11-21 (commit `9b794fd0298cf330495fce65a3bd8d4859b376f4`). El mantenedor debe revisarlo antes de considerarlo una declaración definitiva.

## Datos procesados localmente

- La aplicación captura la pantalla o un área seleccionada para reconocer texto.
- El reconocimiento OCR y el procesamiento auxiliar se realizan en el dispositivo mediante componentes locales/de Windows.
- La aplicación mantiene configuración, preferencias y caché de traducción locales.
- La aplicación escribe logs en `%LOCALAPPDATA%\TraduSaga\Logs`. En builds Release, `log.txt` recibe eventos de nivel Warning o superior, con rotación diaria y retención de hasta 10 archivos. En builds Debug también se crea `trace.txt`, que recibe eventos Verbose y no tiene un límite de retención configurado. Aún está pendiente auditar todos los puntos de log para determinar si puede registrarse algún dato de texto. Los logs permanecen después de cerrar la aplicación; para eliminarlos, cierra la aplicación y borra esa carpeta.

## Datos enviados a servicios externos

El texto reconocido mediante captura/OCR puede enviarse al proveedor de traducción seleccionado. El código revisado contiene los siguientes destinos:

| Proveedor | Host(s) identificados | Datos enviados |
|---|---|---|
| Google | `translate.googleapis.com`, `clients5.google.com` | Texto que se traducirá y códigos de idioma |
| DeepL | `api-free.deepl.com` o `api.deepl.com` | Texto, idiomas y clave de API en el encabezado de autorización |
| Yandex | `translate.api.cloud.yandex.net` | Texto, idiomas y clave de API en el encabezado de autorización |

La aplicación muestra una ventana de consentimiento específica para cada proveedor. La opción predeterminada es `Unknown`; sin autorización, el envío no debería continuar. El usuario puede permitir, denegar o cancelar, y puede cambiar/borrar el estado en la configuración. La ventana de consentimiento muestra un enlace a la política de privacidad del proveedor.

Políticas de los proveedores:
- [Google Privacy Policy](https://policies.google.com/privacy)
- [DeepL Privacy Policy](https://www.deepl.com/privacy)
- [Yandex Privacy Policy](https://yandex.com/legal/confidential/)

La transmisión depende del proveedor seleccionado y de la decisión del usuario. La política del proveedor y las condiciones de la cuenta/API también se aplican al contenido enviado.

## Claves de API

Las claves de DeepL y Yandex se almacenan en archivos locales bajo `%LOCALAPPDATA%\TraduSaga\Secrets` y están protegidas por Windows DPAPI con ámbito `CurrentUser`. Solo se envían al servicio correspondiente como credenciales de autorización de la solicitud. No incluyas claves de API en issues, logs, commits ni archivos de configuración compartidos.

## Cambios en Windows

La aplicación puede ofrecer la instalación de capacidades oficiales de idioma de Windows para OCR y TTS. El código usa `Get-WindowsCapability` y `Add-WindowsCapability` mediante PowerShell y solicita elevación a través de UAC (`runas`). La interfaz muestra una pregunta antes de instalar. La instalación es opcional y puede requerir componentes obtenidos por el propio mecanismo de mantenimiento de Windows. La aplicación no debe instalar estas capacidades silenciosamente.

## Telemetría

En la inspección estática del código de la aplicación en este checkout no se identificó ningún endpoint de telemetría propio de TraduSaga. Esto no garantiza que todos los componentes, dependencias o versiones carezcan de telemetría; aún está pendiente el análisis de dependencias y binarios distribuidos.

## Comprobación de actualizaciones

En cada inicio, la aplicación consulta la API pública de GitHub `https://api.github.com/repos/maiconwiss/TraduSaga/releases/latest` para comprobar si existe una versión estable más reciente. La solicitud transmite a GitHub los metadatos normales de conexión HTTP, como la dirección IP; no incluye texto reconocido/capturado, configuración ni claves de API. La aplicación no descarga ni instala actualizaciones automáticamente. Si hay una versión nueva, el usuario puede abrir la página oficial de Releases para descargarla manualmente.

## Conservación y eliminación

- El texto enviado a proveedores externos está sujeto a las políticas y condiciones de esos proveedores.
- El usuario puede eliminar los logs locales después de cerrar la aplicación y borrar la carpeta `%LOCALAPPDATA%\TraduSaga\Logs`.
- Las claves almacenadas pueden eliminarse mediante las opciones de borrado de la configuración de la aplicación o quitando sus respectivos registros locales.
- La eliminación de la configuración local debe documentarse en la versión distribuida.

## Contacto y revisión

Esta política debe actualizarse cada vez que se añadan proveedores, endpoints, telemetría, descargas, servicios o integraciones. La versión final debe incluir la fecha de entrada en vigor e indicar a Maicon Wissmann como contacto a través de GitHub.
