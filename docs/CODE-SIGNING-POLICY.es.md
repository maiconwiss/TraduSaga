[PT](CODE-SIGNING-POLICY.md) | [EN](CODE-SIGNING-POLICY.en.md) | [ES](CODE-SIGNING-POLICY.es.md)

# Política de firma de código

**Estado:** el proyecto está en proceso de presentación a SignPath Foundation. Todavía no hay un workflow de firma SignPath en los archivos de este checkout.

## Situación actual

No uses la declaración “Free code signing provided by SignPath.io, certificate by SignPath Foundation” sin confirmación de aprobación formal y pruebas de que el servicio está efectivamente configurado para el proyecto.

## Alcance futuro

Solo podrán enviarse para firma los binarios propios de TraduSaga, compilados a partir del código fuente y los scripts versionados del repositorio. Las bibliotecas de terceros pueden formar parte del paquete, pero no deben firmarse como si fueran código propio de TraduSaga.

Cada release deberá tener:
- tag y commit de origen identificables;
- workflow de GitHub Actions asociado;
- artefacto sin firmar almacenado como artifact del workflow;
- hash SHA-256 del artefacto;
- verificación del origen/branch conforme a la política configurada en SignPath;
- metadatos de producto y versión coherentes en todos los binarios propios;
- aprobación manual antes de firmar el release.

## Papeles conocidos

| Papel | Situación documentada |
|---|---|
| Authors | Maicon Wissmann, propietario del proyecto. |
| Reviewers | No hay ningún revisor independiente confirmado; el propietario del proyecto sigue los cambios. |
| Approvers | Maicon Wissmann, propietario del proyecto; confirmar con SignPath si puede acumular este papel durante la presentación. |

No inventes miembros ni equipos. Actualiza esta sección solo después de confirmar las personas y permisos reales.

## Seguridad de la cuenta

Todos los miembros que se incorporen al equipo deben usar MFA en GitHub y SignPath. Los secrets y tokens solo deberán existir en GitHub Secrets/entornos protegidos, nunca en el código ni en los artefactos.

## Configuración pendiente

Tras la aprobación y la creación de la organización/proyecto en SignPath, completa únicamente los identificadores y parámetros reales proporcionados por la plataforma: organization ID, project slug, signing policy slug, artifact configuration y API token. Restringe las compilaciones confiables a branches autorizadas y exige aprobación manual para cada solicitud de firma de release.

## Declaración posterior a la aprobación

Solo después de la aprobación formal, inserta exactamente:

> Free code signing provided by SignPath.io, certificate by SignPath Foundation

## Privacidad

Consulta [../PRIVACY.md](../PRIVACY.es.md). La política final también deberá mencionar las políticas de los proveedores externos de traducción utilizados por la aplicación.
