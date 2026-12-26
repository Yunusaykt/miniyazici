# Mini Yazıcı

[Türkçe](README.md) | **English**

A Windows app for 58 mm Bluetooth mini thermal printers. Print images, documents, notes and QR codes from your computer without the phone app. It can also give the printer its own IP address, so POS and ordering software sees it as a regular receipt printer.

("Mini Yazıcı" is Turkish for "mini printer".)

<img src="docs/yazici.jpg" width="230" align="right" alt="Polosmart PSM147 mini printer">

**[Download the installer](https://github.com/Yunusaykt/miniyazici/releases/latest)** (Windows 10/11, 64-bit)

Free, with an interface in English and Turkish.

## Will it work with my printer?

If the Bluetooth name of your printer starts with `MXW` (usually `MXW01`), it most likely will. To check, turn the printer on and look at the Bluetooth list on your phone.

| Printer | Status |
| --- | --- |
| Polosmart PSM147 (Bluetooth name MXW01) | Tested, works |
| Other mini and cat printers named MXW01 | Same protocol, expected to work but untested |
| Models such as GB01, GB02, GB03, GT01, MX05 | Will not work, they use a different protocol. Try [rbaron/catprinter](https://github.com/rbaron/catprinter) |

If you tried another brand, [let us know](https://github.com/Yunusaykt/miniyazici/issues) and we will add it to the list.

## What it does

![Image page](docs/en/image.png)

- **Images:** brightness, contrast, sharpness, cropping and rotation. Large pictures can be split into 2-4 strips to make a poster.
- **Documents:** PDF, Word, Excel and PowerPoint. Trims page margins and can print sideways for larger text. Office files need Office on the computer.
- **Text:** ready-made templates such as to-do lists, shopping lists and shipping labels.
- **QR and barcodes:** links, Wi-Fi, contact cards, EAN-13, EAN-8, Code 128, Code 39.
- **Drawing:** draw with a mouse or pen and print it.
- **Ctrl+P:** shows up as a printer in Windows, so you can print from Word, Chrome or anything else.
- **History:** find earlier prints and print them again.
- **Paper saving:** shortens long gaps and rewinds the paper a little between prints.

| | |
| --- | --- |
| ![Text page](docs/en/text.png) | ![QR page](docs/en/qr.png) |
| ![Dark theme](docs/en/dark-theme.png) | ![Settings](docs/en/settings.png) |

## Work mode: use it as a receipt printer

![Work mode](docs/en/work-mode.png)

Handy when you want to test receipt printing in your software but don't own a network printer.

1. Switch the app to **Work mode**.
2. Click **Find free address**, then **Set up**. Windows asks for administrator permission once.
3. Add a network printer in your POS or ordering software: the IP shown in the app, port `9100`, 58 mm paper.

Incoming ESC/POS receipts appear on screen. You choose whether they print right away, wait for your approval, or stay on screen without using any paper. 80 mm receipts are scaled to fit 58 mm. The app also answers printer status queries (paper, online).

By default only your own computer can reach this address. You can open it to other devices on the network from the same page.

## Installation

1. Download `MiniYaziciKurulum.exe` from the [latest release](https://github.com/Yunusaykt/miniyazici/releases/latest) and run it.
2. The file is not signed, so Windows may warn about an unknown publisher. You can continue with "More info" and "Run anyway". If you would rather not, build it from source as shown below.
3. Pick the language, folder, shortcut and Ctrl+P printer in the wizard.
4. Turn the printer on. The app finds it by itself; there is no need to pair it in Windows Bluetooth settings.

The printer connects to one device at a time. If it can't be found, close its phone app first.

You can change the language under **Settings > Appearance > Language**.

## AykutTech apps

If you find Mini Yazıcı useful, have a look at the web apps on [aykuttech.web.app](https://aykuttech.web.app/) (in Turkish):

- [CizAPP](https://cizapp.web.app/): a digital notebook for drawing and notes.
- [Oda Kumbarası](https://oda-kumbarasi.web.app/): track shared expenses and debts in one place.
- [AykutTechPlay](https://aykuttechplay.web.app/): games you play in the browser.

## Privacy

The app sends nothing to the internet and needs no account. Settings and print history stay on your computer in `%LOCALAPPDATA%\MiniYazici`.

## Building from source

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download), plus [Inno Setup 6](https://jrsoftware.org/isinfo.php) if you want to create the installer.

```powershell
dotnet run --project src/MiniYazici
dotnet test tests/MiniYazici.Tests
.\kurulum\derle.ps1
```

The last command creates `cikti\MiniYaziciKurulum.exe`.

The source code uses Turkish names. To add a language, start from `src/MiniYazici.Core/Diller/en.json`: the keys are the Turkish texts, the values are their translations.

## MXW01 protocol notes

For anyone writing their own software. All of this was tried on a PSM147:

- Service `AE30`. Commands are written to `AE01`, replies arrive on `AE02`, image data goes to `AE03`.
- Packet: `22 21 | command | 00 | length (2 bytes, little endian) | payload | CRC8 | FF`. The CRC8 covers the payload only, polynomial `07`.
- A line is 384 dots. In 1-bit mode the leftmost dot is the lowest bit of the byte.
- Order: `A2` darkness, `A9` print request (accepted if the first reply byte is 0), image data, `AD` end of data, then the printer sends `AA` when it is done.
- The `A2` heat value is 0-255. The factory setting is 93, and 100-150 is dark. Values above 150 may damage the paper.
- `A4` rewinds the paper and its unit is millimeters. We took it for dot lines and sent 80; the paper went back about 77 mm and the prints overlapped.
- The reply to `A4` arrives before the movement ends. An `A9` sent right after it can be rejected, so wait a moment and retry.
- In the `A1` status reply, byte 3 is the battery percentage, byte 4 the temperature, byte 6 the error flag and byte 7 the error code (1 and 9 no paper, 4 overheated, 8 low battery). Counting starts at 0.
- There is a 16-level gray (4-bit) mode, but it came out faint on our printer. That is why the app prints photos in 1-bit too.

## Credits

These projects helped with the protocol: [jeremy46231/MXW01-catprinter](https://github.com/jeremy46231/MXW01-catprinter), [MaikelChan/CatPrinterBLE](https://github.com/MaikelChan/CatPrinterBLE), [clementvp/mxw01-thermal-printer](https://github.com/clementvp/mxw01-thermal-printer). Barcodes and QR codes use [ZXing.Net](https://github.com/micjahn/ZXing.Net).

This project is not affiliated with Polosmart or any other manufacturer.

## License

[MIT](LICENSE)
