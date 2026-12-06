[PT](README.md) | [EN](README.en.md) | [ES](README.es.md)

<p align="center">
  <img src="src/TraduSaga/Resources/Icons/logo_full.png" alt="Logotipo de TraduSaga" width="240">
</p>

# TraduSaga

**Porque ninguna gran historia debería perderse en la traducción.**

TraduSaga es una herramienta que traduce texto reconocido en pantalla en juegos de rol (RPG) y muestra el resultado en una ventana superpuesta. El proyecto busca ayudar a los jugadores a seguir diálogos, misiones e historias aunque no conozcan el idioma original. Está pensado para funcionar sin exigir cambios en los archivos originales de los juegos; las funciones disponibles dependen de las capacidades y la configuración de la aplicación.

Todo comenzó mientras jugaba *Final Fantasy XIV*: incluso con un nivel avanzado de inglés, me costaba comprender plenamente la narrativa. Tras buscar una herramienta que cubriera esa necesidad y no encontrarla, decidí crear una solución inicialmente para uso personal. [Lee la historia completa de TraduSaga](docs/HISTORIA-DO-PROJETO.es.md).

TraduSaga es una aplicación de Windows en C#/.NET. Incluye captura de pantalla, reconocimiento óptico de caracteres (OCR), traducción mediante proveedores externos seleccionables y lectura en voz alta opcional.

## Ejemplo en el juego

La imagen compara el diálogo original en inglés con la versión en portugués durante una partida de *Final Fantasy XIV*.

<p align="center">
  <img src="docs/images/exemplo-traducao-final-fantasy-xiv.jpg" alt="A la izquierda, el diálogo original en inglés; a la derecha, la traducción al portugués brasileño en Final Fantasy XIV" width="960">
</p>

**Firma:** el proyecto está en proceso de presentación a SignPath Foundation. En este checkout no hay un workflow de firma SignPath; actualizaremos esta información cuando avance la presentación y se confirme una configuración o aprobación.

## Funcionalidades

- Captura continua de la pantalla o de un área seleccionada.
- Reconocimiento de texto mediante motores OCR, incluidos Windows OCR y componentes OpenCV.
- Procesamiento auxiliar local para evaluar y filtrar el texto reconocido.
- Traducción con Google Translate, DeepL o Yandex, según la configuración y el consentimiento.
- Ventana superpuesta de traducción, atajos y compatibilidad con entrada mediante control.
- Lectura en voz alta mediante recursos TTS de Windows.

## Requisitos

- Windows 10 versión 2004 (build 19041) o posterior, según el target del proyecto.
- Arquitectura Windows x64.
- El paquete publicado debe incluir los modelos de predicción y las bibliotecas nativas necesarias.
- Puede que se necesiten recursos de idioma OCR/TTS de Windows según los idiomas elegidos.

## Instalación y uso

El paquete oficial para Windows x64 está disponible en [Descargas](#downloads). Comprueba el release y el SHA-256 publicado antes de usar el archivo.

El uso previsto consiste en seleccionar los idiomas de origen y destino, elegir un proveedor de traducción, permitir o denegar el envío de texto a ese proveedor, configurar OCR/TTS e iniciar la captura y la traducción. La interfaz puede solicitar autorización de Windows para instalar paquetes de idioma OCR/TTS; esta operación instala capacidades oficiales de Windows y requiere elevación.

## Modelos de predicción

La compilación usa los cinco modelos `chi`, `eng`, `jap`, `kor` y `rus`, versionados en `models/prediction` en la raíz del repositorio, y los publica junto a la aplicación. Sus versiones internas y hashes SHA-256 están en [models/prediction/README.md](models/prediction/README.md). Para usar otro directorio, indica `-p:TraduSagaPredictionModelsPath="CAMINHO\PARA\prediction"` al ejecutar `dotnet build` o `dotnet publish`.

## Privacidad

Consulta [PRIVACY.md](PRIVACY.es.md). En resumen, el OCR y la captura se realizan localmente; cuando el usuario autoriza un proveedor de traducción, el texto reconocido se envía al servicio correspondiente. El código revisado incluye consentimiento por proveedor y permite cambiar o retirar ese permiso en la configuración.

## Seguridad

Consulta [SECURITY.md](SECURITY.es.md) para informar vulnerabilidades de forma responsable.

## Licencia

El repositorio contiene Apache License 2.0. La licencia del código fuente no sustituye las licencias de fuentes tipográficas, iconos, modelos, bibliotecas nativas y dependencias de terceros. Consulta el informe [docs/SIGNPATH-READINESS.md](docs/SIGNPATH-READINESS.md).

Partes de TraduSaga se adaptaron de [Translumo](https://github.com/ramjke/Translumo), de `ramjke`, distribuido bajo Apache License 2.0.

## Firma de código

No hay un workflow de firma SignPath en el repositorio de este checkout. El proyecto está en proceso de presentación; no describas los ejecutables como firmados por SignPath sin pruebas de la firma.

Tras la aprobación formal y la configuración efectiva, actualiza esta sección con la declaración aplicable y las personas reales responsables de la autoría, revisión y aprobación, según las indicaciones de la Fundación. Consulta [docs/CODE-SIGNING-POLICY.md](docs/CODE-SIGNING-POLICY.es.md).

## Desarrollo

Consulta [CONTRIBUTING.md](CONTRIBUTING.es.md). La compilación usa .NET 8 y los archivos `packages.lock.json` deben restaurarse en modo bloqueado (`--locked-mode`).

## Descargas

Descarga **TraduSaga 1.2.0 para Windows x64** desde el [release en GitHub](https://github.com/maiconwiss/TraduSaga/releases/tag/v1.2.0) o directamente desde el [archivo ZIP](https://github.com/maiconwiss/TraduSaga/releases/download/v1.2.0/TraduSaga-1.2.0-win-x64.zip).

SHA-256 del ZIP: `4E2696A58D4F5980F5E8D21A6E6775D2DFEC4F45DA11E24598BDAE8C8D981097`.
