---
type: task
status: review
kind: tech
area: architecture
priority: high
assignee:
epic: "[[E06 Отображение и экспедиция]]"
depends:
source: обсуждение E06, 2026-12-22
created: 2026-12-22
updated: 2026-12-22
---

## Описание

Перевести проект с Built-in Render Pipeline на URP до того, как написаны шейдеры карт.

## Критерии готовности

- [x] Пакет URP 17.3.0 (версия, встроенная в Unity 6000.3.17f1).
- [x] Пресеты `Settings/Rendering/URP_PC` и `URP_Mobile`; привязаны к уровням качества: Very Low — Medium (Android, iOS) — мобильный, High и выше (Web, ПК) — ПК.
- [x] Материалы проекта переведены на шейдеры URP, встроенный материал в сценах заменён на `Lit`.
- [ ] Вид сцен в редакторе проверен автором.

## Заметки

- Проверено: рендер сцен и всех материалов в картинки, тесты EditMode 931/931, PlayMode 6/6.
- Не переводились материалы Naninovel (плагин уходит) и простые материалы без освещения (`CardTrail`, `Glow`, `SpriteAdditive`, `SpriteCard`) — в URP работают. `LightenUI` в URP розовый (его шейдер `UI/Lit/Transparent` только для Built-in); нигде не используется — удалить или заменить при необходимости.
- Массовый конвертер URP (`Converters.RunInBatchMode`) в 17.3.0 падает на абстрактном `Base2DMaterialUpgrader`; материалы переведены через `StandardUpgrader`.
