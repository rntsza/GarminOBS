# README languages

## Decision

GitHub renders `README.md` at the repository root as the project page. That file is English so the default view reaches more people. `LEIA-ME.md` stays the Brazilian Portuguese source. The English file is a translation of that text, same sections, no added pages.

Both files open with a relative language line and no flag:

- `README.md`: `English | [Português](LEIA-ME.md)`
- `LEIA-ME.md`: `[English](README.md) | Português`

## Scope

`LEIA-ME.md` changed only by that first line. Commands, flags, paths, URLs, and exit codes stay literal in both files. No contributing, license, or badge section. No application source was edited. No commit.

## Literals kept in the English file

These are product strings, not prose, so the English README does not translate them:

- Buttons and actions: **Conectar Garmin**, **Demonstração**, **Histórico**, **Copiar**, **Prévia**, **Parar**, **Salvar contexto**, **Exportar sessão em CSV**, **Abrir pasta do banco**
- Footer: `Histórico indisponível`
- Window status texts: parado, buscando, conectando, ao vivo, demonstração, reconectando, Bluetooth indisponível, falha na captura
- History situations: `Em curso`, `Encerrada`, `Interrompida`
- CSV header and the demo expression `passo`, as written in `LEIA-ME.md`
- Flag placeholders `<arquivo.sqlite3>` and `<pasta>`, including `<arquivo.sqlite3>.error.txt` and `<pasta>.error.txt`

OBS chrome in the English file uses **Browser** and **Local file**. In `LEIA-ME.md` those labels are **Navegador** and **Arquivo local**. `soma / contagem` is `sum / count` in English. Decimal commas `8,5` and `6,5` are `8.5` and `6.5`.

`380 × 160` and `760 × 240` stay as suggested OBS source sizes. They are not described as C# constants.
