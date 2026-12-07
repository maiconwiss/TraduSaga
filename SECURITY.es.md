[PT](SECURITY.md) | [EN](SECURITY.en.md) | [ES](SECURITY.es.md)

# Política de seguridad

## Informar de una vulnerabilidad

No publiques detalles explotables de una vulnerabilidad en una issue pública.

Usa la función **Private vulnerability reporting** de GitHub para este repositorio, que está habilitada. Si no está disponible, contacta con el propietario del proyecto, Maicon Wissmann, a través de GitHub y solicita un medio seguro para compartir los detalles. No publiques detalles explotables en una issue pública.

Cuando sea posible, incluye:
- versión/commit afectado;
- sistema operativo y condiciones necesarias;
- pasos mínimos para reproducirlo;
- impacto observado;
- logs o prueba de concepto sin datos personales, credenciales ni secretos reales.

## Plazos y coordinación

El mantenedor confirmará la recepción lo antes posible, investigará el informe y coordinará una corrección y una divulgación responsable. Por el momento no hay un SLA formal publicado.

## Alcance

El alcance incluye la aplicación TraduSaga, su código, scripts de build, workflows y artefactos oficiales. Las vulnerabilidades en servicios externos o bibliotecas de terceros deben comunicarse a sus respectivos mantenedores, sin dejar de informar del impacto en TraduSaga.

## Buenas prácticas

- Nunca envíes contraseñas, tokens, claves de API ni certificados en issues/PRs.
- No desactives el antivirus, Smart App Control, SmartScreen, UAC ni otros controles de Windows para ejecutar la aplicación.
- Descarga versiones únicamente desde un canal oficial verificable.
