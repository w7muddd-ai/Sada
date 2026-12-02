<p align="center"><img src="docs/logo.png" width="96"></p>

<h1 align="center">صدى — Sada Control Center</h1>
<p align="center">Macro Pad + Audio Mixer + Hotkey Manager لنظام Windows</p>

---

## ما هو صدى؟

برنامج سطح مكتب لـ Windows 10/11 يجمع في مكان واحد:

| الجزء | ماذا يفعل فعلياً |
|---|---|
| **لوحة التحكم (Dashboard)** | أزرار قابلة للتخصيص (اسم، أيقونة أو صورة، لون، اختصار)، صفحات متعددة، سحب وإفلات لإعادة الترتيب أو النقل بين الصفحات، وسحب أي برنامج/ملف من مستكشف الملفات لإنشاء زر تلقائياً |
| **الاختصارات (Hotkeys)** | اختصارات عامة على مستوى النظام عبر `RegisterHotKey` تعمل والبرنامج في الخلفية، تسجيل الاختصار بالضغط عليه (Record)، كشف التعارض داخل الملف الشخصي ومع Windows/البرامج الأخرى، تفعيل/تعطيل لكل اختصار أو للكل |
| **الأوامر المتتابعة (Macros)** | كل زر أو اختصار يُنفّذ قائمة أوامر بالترتيب مع تأخير زمني بعد كل أمر |
| **مكسر الصوت (Audio Mixer)** | تحكم حقيقي عبر Windows Core Audio (WASAPI): صوت السماعات، المايك، وكل برنامج على حدة، كتم، مؤشرات مستوى حيّة، تحديث تلقائي للقائمة |
| **الملفات الشخصية (Profiles)** | إنشاء، تعديل، حذف، نسخ، تصدير، استيراد، وأوامر تُنفَّذ تلقائياً عند تفعيل الملف (مثل ضبط مستويات الصوت) |
| **الإعدادات** | التشغيل مع Windows، التصغير إلى System Tray، الاختصارات في الخلفية، العربية/الإنجليزية (فوري)، 3 سمات، حجم الأزرار، استعادة الافتراضي، نسخة احتياطية تصدير/استيراد |

### أنواع الأوامر
فتح برنامج · فتح موقع · تنفيذ أمر (CMD/PowerShell) · فتح ملف/مجلد · تشغيل صوت · التحكم بالصوت (ضبط/رفع/خفض للسماعات أو المايك أو برامج محددة) · كتم/إلغاء كتم · إرسال اختصار كيبورد · مفاتيح الوسائط · لقطة شاشة · تنفيذ زر/ماكرو آخر · تبديل الملف الشخصي · انتظار.

### الملفات الشخصية الجاهزة عند أول تشغيل
- **الألعاب**: YouTube (`Win+Alt+M`)، Discord (`Win+Alt+D`)، Spotify (`Win+Alt+S`)، كتم المايك، لقطة شاشة، الحاسبة (`Win+Alt+C`)، Game Mode (`Ctrl+Alt+G`: يشغّل Discord ثم Spotify ثم Steam ويضبط صوت Discord 80% وSpotify 40%) + صفحة وسائط.
- **البث**: كتم المايك، تسجيل (Xbox Game Bar)، OBS، مؤثر صوتي…
- **اليومي**: المتصفح، YouTube، الحاسبة، Notepad، المستكشف، الإعدادات، و"Morning" يفتح عدة مواقع.

> ملاحظة: بعض التركيبات محجوزة من Windows 11 (مثل `Win+Alt+D` لعرض التاريخ). في هذه الحالة يظهر بجانب الاختصار تنبيه «غير فعّال: مستخدم من Windows أو برنامج آخر» — اختر تركيبة أخرى من شاشة التعديل.

---

## للمستخدم: التثبيت

1. شغّل `SadaSetup-x.y.z.exe`.
2. لا يحتاج صلاحيات مدير، ولا .NET، ولا إنترنت، ولا حساب.
3. الإزالة من «الإعدادات ← التطبيقات» كأي برنامج (يسألك هل تحذف إعداداتك أيضاً).

**نقل الإعدادات لجهاز آخر:** الإعدادات ← «تصدير نسخة احتياطية» ثم «استيراد» على الجهاز الآخر. الصور المخصصة للأزرار مضمّنة داخل الملف.

---

## للمطوّر: البناء

### المتطلبات (على جهاز التطوير فقط)
- Windows 10/11
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- [Inno Setup 6](https://jrsoftware.org/isdl.php) — لإنشاء ملف التثبيت
- اختياري: Visual Studio 2022 (افتح `Sada.sln`) أو VS Code / Rider

### التشغيل أثناء التطوير
```powershell
dotnet run --project src/Sada
```

### إنشاء ملف التثبيت
```powershell
./build.ps1 -Version 1.0.0
# الناتج: installer\Output\SadaSetup-1.0.0.exe
```
`build.ps1` ينفّذ `dotnet publish` (self-contained, win-x64 — يتضمن .NET داخل البرنامج) ثم Inno Setup.

### البناء في السحابة (بدون تثبيت أي شيء)
ارفع المشروع إلى GitHub: ملف `.github/workflows/build.yml` يبني ملف التثبيت تلقائياً مع كل push (تجده في Actions ← Artifacts).
لإصدار نسخة: `git tag v1.0.0 && git push --tags` ← يُنشأ GitHub Release وعليه ملف التثبيت.

---

## البنية التقنية

| | |
|---|---|
| اللغة/الإطار | C# 12 · .NET 8 · WPF |
| الحفظ | SQLite (`Microsoft.Data.Sqlite`) |
| الصوت | Windows Core Audio APIs عبر `NAudio.Wasapi` (IMMDeviceEnumerator, IAudioEndpointVolume, IAudioSessionManager2, ISimpleAudioVolume, IAudioMeterInformation) |
| الاختصارات | `RegisterHotKey` / `WM_HOTKEY` للاختصارات العامة · `WH_KEYBOARD_LL` مؤقت أثناء التسجيل فقط |
| المحاكاة | `SendInput` لإرسال الاختصارات ومفاتيح الوسائط |
| التثبيت | Inno Setup 6 (EXE، تثبيت لكل مستخدم) |

```
src/Sada/
├─ App.xaml(.cs)          بدء التشغيل، نسخة واحدة فقط، معالجة الأخطاء، Tray
├─ AppState.cs            الحالة العامة + الحفظ المؤجل (400ms) + الحفظ عند الخروج
├─ Models/                Profile, DeckPage, DeckButton, HotkeyEntry, ActionStep, HotkeyCombo, AppSettings
├─ Services/
│  ├─ Database.cs         SQLite
│  ├─ HotkeyService.cs    الاختصارات العامة + كشف التعارض
│  ├─ KeyboardRecorder.cs تسجيل الاختصار (Low-Level Hook مؤقت)
│  ├─ AudioService.cs     Core Audio: الأجهزة والجلسات لكل برنامج
│  ├─ ActionExecutor.cs   تنفيذ الأوامر بالتتابع
│  ├─ InputSimulator.cs   SendInput
│  ├─ BackupService.cs    تصدير/استيراد + فحص التحديثات
│  ├─ SystemServices.cs   Tray, Screenshot, Icons, Startup, Notifier
│  └─ DefaultData.cs      الملفات الشخصية الافتراضية
├─ Localization/          Loc (تبديل فوري) + Strings (عربي/إنجليزي)
├─ Themes/                Dark / Midnight / Light + Controls.xaml (كل الأنماط)
└─ Views/                 MainWindow + الصفحات الخمس + المحرر + عناصر التحكم
```

### قاعدة البيانات وطريقة الحفظ
المسار: `%LOCALAPPDATA%\Sada\sada.db` (والسجل في `%LOCALAPPDATA%\Sada\logs`، والصور في `...\icons`).

```sql
meta(key TEXT PRIMARY KEY, value TEXT)            -- schema_version = 1
settings(key TEXT PRIMARY KEY, value TEXT)        -- 'app' => AppSettings (JSON)
profiles(id TEXT PRIMARY KEY, name TEXT, sort INTEGER,
         data TEXT,                               -- الملف الشخصي كاملاً (JSON)
         updated_utc TEXT)
```
كل ملف شخصي يُخزَّن كمستند JSON (صفحات ← أزرار ← أوامر، واختصارات)، فإضافة حقول جديدة مستقبلاً لا تحتاج ترحيل قاعدة بيانات. يعمل SQLite بوضع WAL، والتغييرات تُجمَّع وتُكتب بعد 400ms، وتُحفظ فوراً عند الإغلاق أو تسجيل خروج Windows.

### إضافة لغة
أضف عموداً في `Localization/Strings.cs` وخياراً في `SettingsPage`. كل النصوص في الواجهة تستخدم `{l:L Key}` وتتحدث فوراً.

### التحديثات التلقائية (جاهزة للمستقبل)
في الإعدادات حقل «عنوان ملف التحديثات». ضع فيه رابط ملف JSON مثل `docs/update-example.json` (يمكن استضافته على GitHub)، وسيعرض البرنامج الإصدار الجديد ويفتح رابط التنزيل. البرنامج لا يتصل بالإنترنت إطلاقاً إن بقي الحقل فارغاً. الخطوة التالية الممكنة: تنزيل المثبّت وتشغيله بصمت `/VERYSILENT`.

### حدود معروفة (من Windows نفسه)
- Windows يمنع إرسال المفاتيح (SendInput) إلى نافذة تعمل كمسؤول إذا كان صدى لا يعمل كمسؤول.
- بعض الألعاب ذات أنظمة مكافحة الغش تتجاهل المفاتيح المحاكاة؛ الاختصارات العامة وفتح البرامج والتحكم بالصوت لا تتأثر.
- اختصارات محجوزة من Windows (مثل `Win+L`) لا يمكن لأي برنامج استخدامها، ويظهر تنبيه عند اختيارها.
