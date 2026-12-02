# Як зібрати

## Мовний пакет `kupala_lang_uk.pac`

```
python3 tools/mk_lang_pac.py lang/uk kupala_lang_uk.pac
```

Пакет — LOD v500 без стиснення, файли відсортовані за назвою. Скрипт друкує SHA-256.
Для 1.0.4 має вийти `FCA30AC6F543E4F47B72F390E2DE488772E808A847B8D3839BD253AECE91E9DD` (58 файлів, 859 313 байт).

У грі пакет лежить у `Mods\KupalaT10Pak\Data\kupala_lang_uk.pac`. ERA бере текст із `.pac` раніше, ніж окремі `.txt`, тому кожну правку тексту треба вносити сюди і перезбирати пакет.

Файли в `lang/uk` — cp1251, рядки CRLF. Відкривайте їх у цьому кодуванні, інакше зіпсуєте літери.

## Установник, Kupala.exe, OneFile

C# під .NET Framework 4.x (Windows 7+). Будь-яким компілятором C# 5, наприклад:

```
csc /target:winexe /out:Kupala.exe /win32icon:launcher/icon.ico launcher/KupalaLauncher.cs
csc /target:winexe /out:setup_stub.exe installer/KupalaSetup.cs
csc /target:winexe /out:kgs.exe onefile/KupalaGameSetup.cs
```

Потрібні збірки: System.Windows.Forms, System.Drawing, System.IO.Compression, System.IO.Compression.FileSystem, Microsoft.CSharp.

**Формат установника:** `setup_stub.exe` + `payload.zip` (файли мода і `MANIFEST_SETUP.tsv`) + 16 байт у кінці: Int64 довжина stub і рядок `KUPALA02`.

**MANIFEST_SETUP.tsv:** `шлях \t розмір \t sha256 \t дія \t base`. Файл гри замінюється тільки тоді, коли його поточний SHA збігається з одним із `base` (кілька — через `|`).
