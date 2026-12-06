[PT](CONTRIBUTING.md) | [EN](CONTRIBUTING.en.md) | [ES](CONTRIBUTING.es.md)

# Cómo contribuir

## Proceso de contribución

1. Abre una issue para debatir cambios importantes antes de implementar funcionalidades grandes.
2. Crea una rama de trabajo.
3. Mantén los cambios pequeños y con un alcance claro.
4. Ejecuta restore en modo bloqueado, build y las pruebas de seguridad.
5. Abre un pull request con la motivación, el resumen, los riesgos, las pruebas ejecutadas y el impacto en privacidad/seguridad.
6. No incluyas binarios, modelos ni herramientas externas sin documentar su origen, versión, hash y licencia.

## Revisión

El workflow actual ejecuta validaciones en los pull requests sin exponer secrets. Los cambios en `.github/workflows`, scripts de build, proyectos MSBuild, manifiestos de dependencias y código de descarga/ejecución requieren especial atención.

El propietario del proyecto es Maicon Wissmann y sigue las contribuciones en GitHub. No afirmes que hubo una revisión independiente si no ocurrió. Las contribuciones de terceros deben esperar la revisión de una persona autorizada por el proyecto antes de incorporarse. Los papeles de Authors, Reviewers y Approvers para la firma aún deben confirmarse con SignPath Foundation.

## Dependencias y modelos

- Fija las versiones y conserva los archivos `packages.lock.json`.
- No añadas feeds NuGet no aprobados.
- No descargues ni ejecutes binarios externos sin un origen confiable y una verificación de integridad.
- Registra la licencia y las atribuciones de cada recurso distribuido.
- Los modelos de predicción deben tener origen, versión, hash SHA-256 y licencia identificables.

## Seguridad y privacidad

Todo cambio que envíe datos fuera del dispositivo, capture la pantalla, modifique Windows, solicite elevación o instale componentes debe explicar el comportamiento y preservar el consentimiento explícito.
