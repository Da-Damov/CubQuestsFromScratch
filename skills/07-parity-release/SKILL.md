# Skill 07 — паритет, сборка, релиз
Читать: SPEC §10; AGENTS.md DoD; scripts/*.sh.
Шаги:
1. Прогнать golden-тесты (fixtures) и тесты валидатора; расхождения чинить в Core.
2. Пройти чек-лист SPEC §10 пункт за пунктом на Desktop и Android; результаты — в коммит-сообщениях.
3. `./scripts/build-all.sh` → artifacts/{win-x64,linux-x64,android-arm,android-x86}.
4. Подпись APK: `./scripts/sign-android.sh` (env KS/KS_ALIAS/KS_PASS; без секретов в репо).
5. `./scripts/push-slop.sh "release candidate"`.
DoD: артефакты собраны, чек-лист без пропусков (пропущенное = PENDING), slop запушен.
Запрещено: выкладывать секреты; менять fixtures молча.
