---
type: task
status: done
kind: tech
area: architecture
priority: high
assignee: Claude
epic: "[[E04 Система команд]]"
depends: "[[T080 Инспектор скриптов - текст файла]]"
source: решение 2026-11-04 (удаление Odin сразу после инспектора скриптов); передача 2026-11-22, задача 5
created: 2026-11-22
updated: 2026-12-19
---

## Описание

Удалить из `develop` Odin и код прототипа: `Code/_Legacy` (asmdef `Code`, `Code.Editor`), `Tests/_Legacy`, сцены и конфиги прототипа. Скрипты прототипа выгружены в `Export/` (T051); прототип остаётся в ветке `main`.

## Критерии готовности

- [x] Ни одного файла с `SerializedFormat: 0`.
- [x] Нет ссылок на `Sirenix`.
- [x] Проект компилируется; EditMode и PlayMode проходят; ушли только тесты прототипа.

## Заметки

- Что удалено — по графу ссылок GUID (скрипт анализа — в отчёте прогона): `Assets/Plugins/Sirenix`, `Code/_Legacy`, `Tests/_Legacy`, сцены `Maps/` (6, убраны из Build Settings), все ассеты, ссылающиеся на скрипты прототипа или Odin: конфиги `Resources/` (карты, группы, колоды, инвентари, локации, крафты, квесты, шаги сюжета, скрипты), префабы прототипа (`CardView`, `CardViewShadow`, `CharacterCardView`, `Expedition/`, UI крафта, инвентаря, квестов, хаба, `DialogueUI`, `HoldButton`, `BTN_Tutorial`, `UILoadButton`). Пустые папки и их `.meta` — тоже.
- Решения агента (ждут проверки автора, [[Вопросы]]): демо-сцена `Code/Architecture/ProceduralAnim/Tests/ProcAnimTest.unity` (модуль E10) использовала `PinTransform` прототипа — он перенесён к сцене (GUID сохранён, поле `m_Mode` с `FormerlySerializedAs`); оставлены префабы без кода прототипа (`Slot`, `UIMenuButton`, `MissionsDecor`, `CardPlace`), арт, материалы, шрифты, звук.
- Сценарии `*.nani` (13) перенесены текстом в `Export/Scenario/Chapters/` (без `.meta`): в `Assets` они давали ошибки импорта Naninovel на командах прототипа (`executeCommandScript` и др.) и попадали в билд через `Resources`. Папка `Resources/` удалена. Naninovel пересобрал `NaninovelData/Transient/Resources/Naninovel/TypeCache.json`.
- Define-символы `ODIN_INSPECTOR*` убраны из `ProjectSettings.asset`.
- Ревью (`gleb-architecture-reviewer`): ссылок на удалённое не найдено. Не сделано (в отчёт): блоки `serializationData` Odin (`SerializedFormat: 2`) в демо-ассетах `ProceduralAnim/Tests` (`ProcAnimTest.unity`, `TestProfile.asset`) — данных не теряют, уйдут при пересохранении; `Bridging/Server` Naninovel — в `.gitignore` (вне задачи).
- Остатки на диске: `.pdb` Odin в `.gitignore` не удалялись `git rm` — папка `Assets/Plugins/Sirenix` удалена с диска.
- Тесты: EditMode 933 → 931 (ушли 2 теста сборки прототипа `Tests`: 1 пройденный и пропущенный `SerializationTest`), 0 пропущенных; PlayMode 6/6.
- Новый код и контент (`Content/`, сцены `Main`, `Scenes/Locations/`, код и тесты вне `_Legacy`) на удалённое не ссылались — проверено обходом ссылок.
- Проверено автором 2026-12-19: ошибок компиляции и missing script нет, `PinTransform` на месте; оставленное (префабы без кода прототипа, `PinTransform`) пока остаётся.
