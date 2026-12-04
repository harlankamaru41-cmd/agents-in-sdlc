---
title: "Lección 8 - Crea y fusiona la PR de la función"
description: "Revisa en conjunto los filtros, las instrucciones, la actualización de la habilidad, el perfil de QA y las pruebas; después, autoriza Agent Merge para gestionar la PR."
authors:
  - geektrainer
lastUpdated: 2026-10-22
---

La implementación de los filtros, las actualizaciones de instrucciones, la actualización de la habilidad, el perfil de control de calidad (QA) y las pruebas están guardados en una rama. Ahora toca revisarlos en conjunto y abrir una solicitud de incorporación de cambios. Fusionaste manualmente la solicitud de incorporación de cambios (PR) de la valoración con estrellas; esta vez dejarás que **Agent Merge** gestione el proceso.

> [!NOTE]
> Lo habitual sería dividir la función, las actualizaciones de instrucciones, la actualización de la habilidad y el agente de QA en varias PR. Para agilizar el taller, has mantenido todo el trabajo de filtrado y del flujo de calidad en una sola sesión y rama, y lo incluirás en esta PR.

En esta lección:

- aprenderás qué es Agent Merge y cómo automatiza el ciclo de vida de una fusión;
- inspeccionarás toda la PR de la función y las pruebas de verificación;
- autorizarás Agent Merge solo después de revisarla y confirmarás que la PR se ha fusionado.

## Escenario

Durante el trabajo de filtrado, has usado Copilot para planificar, implementar y verificar una función. Ahora Tailspin Toys quiere automatizar el resto del trabajo de la PR, pero mantener el control de la autorización para fusionar en manos del desarrollador.

## Presentación de Agent Merge

**Agent Merge** automatiza el trabajo restante para incorporar una solicitud de incorporación de cambios en la aplicación GitHub Copilot. Al activarlo, la sesión de la aplicación lee la solicitud y resuelve los bloqueos: corrige las comprobaciones de integración continua (CI) que fallan, responde a comentarios de revisión y vuelve a aplicar los cambios sobre la rama base cuando hace falta. Después, fusiona la solicitud en cuanto GitHub lo permite. Se ejecuta en segundo plano, sigue funcionando si reinicias la aplicación y se desactiva cuando la PR se ha fusionado.

Hasta ahora has seleccionado tú **Merge pull request**. Agent Merge puede encargarse de esa tarea, pero su capacidad para editar código y fusionarlo sigue requiriendo tu autorización explícita. Revisa las acciones que puede realizar y el trabajo antes de concederle permiso para fusionar.

## Usa Agent Merge para gestionar la PR

Ya has creado y revisado todo el código. Permite que Agent Merge gestione el proceso de la PR.

1. Usa el selector de agentes para seleccionar **Default agent**.
2. Selecciona el menú desplegable junto a **Create PR**.
3. Selecciona **Agent Merge**. El botón cambiará a **Agent Merge**.
4. Selecciona el botón **Agent Merge** para iniciar el proceso. Elegir la opción del menú desplegable no lo inicia por sí solo.

Agent Merge empezará a trabajar. Se encargará de:

- crear la solicitud de incorporación de cambios con un título y una descripción;
- incluir en el cuerpo de la descripción una referencia a la incidencia relacionada, si iniciaste la sesión desde una incidencia;
- volver a aplicar los cambios sobre la rama de destino o resolver posibles conflictos de fusión;
- supervisar el proceso de CI para asegurarse de que se superen todas las comprobaciones;
- supervisar los comentarios de otros desarrolladores o de la revisión de código de Copilot y actualizar los cambios para resolverlos;
- fusionar automáticamente la PR cuando todo termine correctamente, si se lo autorizas.

Vamos a permitir que Agent Merge también fusione la PR cuando se hayan superado todas las comprobaciones.

5. Revisa el diff de la PR y las pruebas de verificación antes de conceder permiso para fusionarla.
6. Selecciona el menú desplegable junto a **Agent Merge**.
7. Confirma que **Merge pull request** está marcado.
8. Pide explícitamente al agente que fusione la PR:

    ```plaintext
    Merge the PR once all required checks and approvals pass. Do not bypass repository protections.
    ```

9. Supervisa el progreso y resuelve los bloqueos que se indiquen. Antes de continuar, confirma que el estado de la PR es **Merged**. Tener habilitado el permiso de fusión o que un agente esté trabajando no significa que la PR ya se haya fusionado.

> [!IMPORTANT]
> Agent Merge no omite las protecciones del repositorio ni los permisos que falten. Resuelve esos bloqueos antes de continuar.

## Resumen y siguientes pasos

Has automatizado varias partes del proceso de desarrollo: la generación de código, las pruebas y la validación, y ahora también el proceso de la solicitud de incorporación de cambios. En esta lección:

- has aprendido qué es Agent Merge y cómo automatiza el ciclo de vida de una fusión;
- has inspeccionado toda la PR de la función y las pruebas de verificación;
- has autorizado Agent Merge solo después de revisarla y has confirmado que la PR se ha fusionado.

A continuación, [usarás un lienzo existente y crearás uno de clasificación][next-lesson] para explorar una forma más completa de inspeccionar, planificar y visualizar el trabajo con el agente.

## Recursos

- [Gestionar incidencias y solicitudes de incorporación de cambios con la aplicación GitHub Copilot][managing-issues-prs]
- [Acerca de la aplicación GitHub Copilot][about-copilot-app]

[next-lesson]: ../9-canvases/
[managing-issues-prs]: https://docs.github.com/copilot/how-tos/github-copilot-app/managing-issues-and-pull-requests
[about-copilot-app]: https://docs.github.com/copilot/concepts/agents/github-copilot-app
