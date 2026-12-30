<!-- Copy of the shared Autodesk MCP User Manual doc (English and Arabic tabs). Keep the two in step. -->

**Language / اللغة:** [English](#english) · [العربية](#arabic)

<a id="english"></a>

# Autodesk MCP User Manual

Last updated: 2026-12-30 (version 1.1.1)

Autodesk MCP lets Claude read and edit the Revit or AutoCAD model you have open, on your own Windows PC, from plain-language requests. Part 1 is for everyday users, Part 2 for IT staff who install it. An Arabic version follows [below](#arabic).

## Part 1 — For everyday users

### What it does

Claude works on the file open in Revit or AutoCAD 2022–2027 on the same PC. Nothing goes over the network to Revit or AutoCAD, and Claude can only do what the tools below allow.

| Area | Revit | AutoCAD |
| --- | --- | --- |
| Read | Project info, levels, views, elements and their parameters, the current selection, schedule data; since version 0.5.0 also families (with an audit), linked models and quantity take-offs; since version 0.7.0 also the model's warnings, counts and statistics, a health check and a check for empty parameters | Drawing info, layers, entities and their properties, blocks |
| Change | Set parameters, create walls, delete elements, change the selection; since version 0.5.0 also create views and sheets, place views on sheets, tag elements, load families, reload linked models and create schedules; since version 0.7.0 also create levels, grids, rooms, doors, windows and furniture (from loaded families), floors, roofs, beams and dimensions | Create layers, draw lines, polylines, arcs, circles and text, move or modify entities, insert blocks, run commands; since version 0.5.0 also dimensions, multileaders, tables, attribute editing and block explode |
| Export (since version 0.5.0) | PDF and DWG from views and sheets, IFC, Navisworks (NWC, since 0.8.0), schedules as CSV or Excel (XLSX) | PDF from layouts, a DWG copy (optionally an older format) |
| Advanced | Run a short C# script for anything else | Run a short C# script for anything else |

Exported files go to **Documents\AutodeskMcp Exports** (IT can choose another folder). Nothing there is overwritten: a taken name gets " (2)".

Families can be loaded only from **Documents\AutodeskMcp Families** and Revit's own library folders (IT can choose other folders). A family already in the project is kept unless you ask to overwrite it. Reloading a linked model **cannot be undone**.

It also works in AutoCAD-based products such as Civil 3D and Advance Steel, but not in AutoCAD LT.

### Before you start

IT installs it once per PC (Part 2). Then, each time:

1. Start Revit or AutoCAD **normally** from the Start menu or desktop, not with "Run as administrator". Claude and Revit/AutoCAD must run the same way, or they cannot connect.
2. Open the project or drawing you want to work on.
3. Open Claude Desktop.
4. Optional check: ask Claude *"List my running Autodesk instances."* Your program should appear with `reachable: true`.

You can have Revit and AutoCAD open at the same time. If two copies of the same program are open, Claude asks which one you mean.

### Asking Claude

Write what you want in plain words, in English or Arabic. Name the program when both are open, and give units, levels, layers or element IDs when they matter.

| Task | Example request |
| --- | --- |
| Count and list | "How many doors are on Level 2? List them with their type and mark." |
| Check data | "Which walls have an empty Fire Rating parameter?" |
| Fill parameters | "Set the Comments of the selected elements to 'Phase 2'." |
| Schedules | "Show the data of the Door Schedule." |
| Export | "Export sheets A101 and A102 to one PDF." / "Save the Door Schedule as Excel." |
| Model | "Create a wall on Level 1 from 0,0 to 6000,0 mm, 3000 mm high." |
| Model health | "Run a health check on the model." / "List the model's warnings." / "Which doors have an empty Fire Rating?" |
| Create elements | "Add Level 3 at 9 m." / "Put a single door in the wall nearest 2000,0 on Level 1." / "Create a 6 m × 4 m floor on Level 1." |
| Dimensions | "Dimension between grids A and B in the Level 1 plan." |
| Views and sheets | "Create sheet A101 'Ground Floor' and put the Level 1 floor plan in the middle of it." |
| Families | "Audit the families in this project." / "Load the single door from the family folder." |
| Linked models | "Which links are not loaded?" / "List the levels in the structural link." |
| Tags | "Tag all doors and rooms in the Level 1 floor plan." |
| AutoCAD layers | "Create a layer A-ANNO-DIMS in yellow." |
| AutoCAD drawing | "On layer S-STEEL draw a rectangle from 0,0 to 300,150." |
| Quantities | "Take off wall areas and volumes by level in square metres." / "Create a material take-off schedule for floors." |
| AutoCAD annotation | "Dimension this wall line." / "Add a leader saying 'See detail 5'." / "Draw this list as a table." |
| AutoCAD blocks | "Change REV to B on every title block." / "Explode the selected block." |
| AutoCAD edits | "Move everything on layer TEMP by 500,0." |
| Anything else | "Using C#, list every family type in the project with its instance count." |

Tips:

- Ask Claude to **show you first** before a big change: *"List the walls you would change, but do not change them yet."*
- For C# requests, add *"without committing"* when you only want to read data.
- If Claude picks the wrong element, give the element ID (Revit) or handle (AutoCAD).

### Skills (ready-made workflows)

Skills teach Claude how to do common jobs safely, such as a model audit, a quantity take-off, a schedule export, a bulk parameter edit, drawing cleanup or a layer-standards check. You do not name a skill: ask for the job and Claude uses the right one. Every skill that changes something shows a preview and waits for your confirmation first, unless you already told it to go ahead. Deletes and the Revit-to-AutoCAD handoff always ask. C# scripts run without a preview or a question, unless they delete or overwrite something.

| Say | Skill used |
| --- | --- |
| "Audit my Revit model" | `revit-model-audit` (read-only) |
| "Count doors by level" | `revit-quantity-takeoff` (read-only) |
| "Show the door schedule as CSV" | `revit-schedule-export` (changes the model only to create a schedule) |
| "Set Comments to 'Phase 2' on the selected elements" | `revit-parameter-bulk-edit` |
| "Draw a 6 m × 4 m room on Level 1" | `revit-walls-from-description` |
| "Check my layers against AIA" | `autocad-layer-standards` |
| "Clean up this drawing" | `autocad-drawing-cleanup` |
| "Insert this block at these points" | `autocad-block-placement` |
| "Does this cabin drawing match the quotation?" | `autocad-prefab-panels` |
| "Put the Revit level names on the drawing" | `revit-to-autocad-handoff` |
| "It's not working" | `autodesk-troubleshooting` |

The full list, with what each skill does and a glossary of terms, is in the [skills glossary](SKILLS_GLOSSARY.md).

**Installing skills (once per PC):** they are in `AutodeskMcp-Skills-v<version>.zip` on the release page. Claude Code: extract so each skill is at `%USERPROFILE%\.claude\skills\<skill-name>\SKILL.md`. Claude Desktop: zip one skill folder at a time and add it in **Settings → Skills**. Installing the extension does not install skills by itself. Restart Claude afterwards.

### Safety and undo

- **Allow prompts:** Claude asks before using a tool. Read what it is about to do, then click **Allow** or **Deny**. Look closely at delete requests and C# scripts.
- **Undo:** each change made with a dedicated editing tool (such as setting parameters, creating walls or drawing entities) is one step in the program's history. Press **Ctrl+Z** in Revit or AutoCAD to reverse it. This is not guaranteed for AutoCAD commands or C# scripts: they may take several undo steps, and some effects, such as writing a file, cannot be undone this way. Save before allowing them.
- **Work on copies** while you learn the tool, and save before large changes.
- **Nothing runs while you are busy:** if a dialog is open (Revit) or a command is running (AutoCAD), Claude waits or reports that the program is busy. Requests still waiting after the busy timeout (2 minutes by default) are cancelled and never run.
- **C# scripts** run inside Revit or AutoCAD with your Windows rights. Claude runs them without showing the code or asking first, except to delete or overwrite something; ask for the code if you want to see it. Your Claude app may still show its own **Allow** prompt. IT can turn scripts off (Part 2).
- **Only you:** the connection accepts your own Windows account on this PC, and nothing listens on the network.

### Troubleshooting

| What you see | Likely cause | What to do |
| --- | --- | --- |
| Claude has no Autodesk tools | Claude was open during install | Quit Claude fully (tray icon → Quit) and reopen it |
| "No running revit/autocad instance with the Autodesk MCP add-in was found" | Add-in did not load, or the program was started before install | Close and restart Revit/AutoCAD; choose **Always Load** if asked; then tell IT |
| Instance listed but `reachable: false`, or "not owned by the current user" | One program runs as administrator and the other does not | Start both normally, not "Run as administrator" |
| "busy" or a timeout | A dialog is open or a command is running | Close the dialog or press **Esc**, then ask again |
| "… modifications are disabled" | IT turned off changes on this PC | Read-only use only; ask IT if you need changes |
| Claude says a tool's output is too large | The reply is bigger than the Claude app accepts | Ask for less, or have IT lower the maximum reply size (Part 2) |
| "Code execution is disabled" | IT turned off C# scripts and AutoCAD command-line input | Ask for the result without them, type the AutoCAD command yourself, or ask IT |
| Wrong element changed | The request was ambiguous | Press **Ctrl+Z**, then repeat with the element ID or handle |
| addinSetup lists "problems" (extension only) | Revit/AutoCAD was open, so its add-in file was in use | Close Revit/AutoCAD, quit and reopen Claude, then start Revit/AutoCAD |

Still stuck? Send IT the time it happened, Claude's exact message, and the newest log from `%LOCALAPPDATA%\AutodeskMcp\logs`.

## Part 2 — For IT staff

### Requirements and supported versions

- Windows 10 or 11, 64-bit. No administrator rights and no separate .NET install are needed; everything installs per user.
- Claude Desktop or Claude Code on the same PC, signed in.
- The Revit and AutoCAD years below. Tools were run live on Revit 2024 and 2026 and on AutoCAD 2024, 2026 and 2027, not every tool or case; the other years are built but not run.

| Year | Revit add-in runtime | AutoCAD release | AutoCAD add-in runtime |
| --- | --- | --- | --- |
| 2027 | .NET 10 | R26.0 | .NET 10 |
| 2026 | .NET 8 | R25.1 | .NET 8 |
| 2025 | .NET 8 | R25.0 | .NET 8 |
| 2024 | .NET Framework 4.8 | R24.3 | .NET Framework 4.8 |
| 2023 | .NET Framework 4.8 | R24.2 | .NET Framework 4.8 |
| 2022 | .NET Framework 4.8 | R24.1 | .NET Framework 4.8 |

Download from the [latest release](https://github.com/s81/Autodesk--mcp/releases/latest): **`AutodeskMcp-v<version>.mcpb`** (Claude Desktop extension, easiest) or **`AutodeskMcp-All-v<version>.zip`** (installer script). Checksums are in `SHA256SUMS.txt`.

### Install, connect Claude, update and remove

**Easiest: the Claude Desktop extension (.mcpb).** It installs the MCP server and the add-ins in one step, with no zip, PowerShell or config editing.

1. Close Revit and AutoCAD.
2. Download **`AutodeskMcp-v<version>.mcpb`**.
3. In Claude Desktop open **Settings → Desktop app → Manage** (next to Extensions; **Settings → Extensions** in older versions) → **Advanced settings** → **Install Extension…**, choose the file and follow the prompts. The extension is not code-signed yet, so Claude may warn about that.
4. In the extension's settings choose whether to install the add-ins (**Install Revit/AutoCAD add-ins**, on by default; turn it off only if IT installs them another way), whether to allow changes and C# scripts, and the busy timeout. The last three are written to `config.json` (below).
5. Start Revit/AutoCAD. While **Install Revit/AutoCAD add-ins** is on, each time Claude starts the extension, it copies the add-ins for every year installed under `C:\Program Files\Autodesk`, copying only changed files. Ask Claude *"List my running Autodesk instances."*: `addinSetup` shows what was installed and any `problems` (for example, a DLL in use because Revit was open: close it and restart Claude).

To update, install the new .mcpb the same way. Removing the extension in Claude does not remove the add-ins; run `install.ps1 -Uninstall` from the zip for that. Use only one method per PC: the extension or the installer script below.

**Alternative: zip and installer script.**

Install, signed in as the person who will use it:

1. Right-click the zip → **Properties** → tick **Unblock** if shown → **OK**. Do this before extracting; the 2022–2024 programs can refuse blocked DLLs.
2. Extract it, for example to `C:\AutodeskMcp`.
3. Close Revit and AutoCAD.
4. In the extracted folder's address bar, type `powershell` and press Enter, then run:

```powershell
powershell -ExecutionPolicy Bypass -File scripts\install.ps1
```

With no options it installs for every Revit and AutoCAD year found under `C:\Program Files\Autodesk`. To choose, add one year per run, such as `-RevitYears 2024` or `-AutoCADYears 2026`, or skip a product with `-SkipRevit` or `-SkipAutoCAD`.

Connect Claude Desktop: open **Settings → Developer → Edit Config** and add this to `claude_desktop_config.json` (replace `<user>` with the Windows user name; the installer prints the exact path):

```json
{
  "mcpServers": {
    "autodesk": { "command": "C:\\Users\\<user>\\AppData\\Local\\AutodeskMcp\\server\\AutodeskMcp.Server.exe" }
  }
}
```

Then quit Claude fully (tray icon → Quit) and reopen it. For Claude Code, run the `claude mcp add autodesk -- "…\AutodeskMcp.Server.exe"` line the installer prints.

Update: download the new zip, unblock and extract it, close Revit, AutoCAD and Claude, and run the same install command. The Claude config does not change.

Remove:

```powershell
powershell -ExecutionPolicy Bypass -File scripts\install.ps1 -Uninstall
```

Then delete the `autodesk` entry from the Claude config. Settings and logs stay in `%LOCALAPPDATA%\AutodeskMcp` until you delete that folder.

### Settings, security and where files live

Policy lives in `%LOCALAPPDATA%\AutodeskMcp\config.json`. Create it if it is missing; Revit and AutoCAD read it when they start, so restart them after a change. The add-in enforces it, so Claude cannot bypass it. If the file exists but cannot be read (a typing mistake, for example), changes and scripts are off until you fix or delete it.

With the Claude Desktop extension, change `allowModifications`, `allowCodeExecution`, `mainThreadTimeoutSeconds`, the export folder and the family folders in the extension's settings instead: it writes them to this file each time Claude starts, so hand edits to those keys are replaced. (Leaving a folder setting empty in the extension keeps whatever the file already says.)

```json
{
  "enabled": true,
  "allowModifications": true,
  "allowCodeExecution": true,
  "mainThreadTimeoutSeconds": 120,
  "exportFolder": "",
  "familyFolders": "",
  "confirmSaveAndSync": true
}
```

| Setting | Default | Effect when changed |
| --- | --- | --- |
| `familyFolders` (since 0.5.0) | empty: `Documents\AutodeskMcp Families` and Revit's library paths | Full paths separated by `;`: the only folders families can be loaded from |
| `exportFolder` (since 0.5.0) | empty: `Documents\AutodeskMcp Exports` | A full path (local or network share): the only folder exports write to. Exports also work when changes are disabled |
| `confirmSaveAndSync` (since 0.8.0) | true | true: Revit shows a Yes/No dialog before `revit_save_document` and `revit_sync_with_central` act, and only you can answer it. false: they act without asking (they still need `allowModifications`) |
| `enabled` | true | false: the add-in does not accept connections at all |
| `allowModifications` | true | false: read-only; every tool that changes a model or drawing is refused |
| `allowCodeExecution` | true | false: C# scripts are refused, and (since 0.5.0) so is `autocad_send_command`, which can run AutoLISP |
| `mainThreadTimeoutSeconds` | 120 | How long a request waits for a busy program before it is cancelled (it never runs late) |

For most users, a safe start is `allowCodeExecution: false`; turn it on for people who need scripts. For a one-page summary to give to a security review, see the [security and privacy note](SECURITY_PRIVACY.md).

Two more settings (since 0.5.0) belong to the server, not to `config.json`. Set them in the extension's settings, or as environment variables of the server, and restart Claude:

| Setting | Default | Effect when changed |
| --- | --- | --- |
| Toolsets (`AUTODESK_MCP_TOOLSETS`) | `all` | Offers Claude only some groups of tools, to save context. Comma separated: `revit`, `autocad`, `revit-core`, `revit-model`, `revit-docs`, `revit-families`, `autocad-core`, `autocad-annotation`, `autocad-prefab`, `export`, `scripts`. Claude can add a group during a conversation, so this is **not** a security setting |
| Maximum reply size (`AUTODESK_MCP_MAX_RESPONSE_CHARS`) | 48000 characters | Longer replies are shortened and say so; Claude then reads the rest in pages |

Security:

- The connection is a local named pipe that accepts only the current Windows user, and each request carries a random 256-bit token stored in the user's profile. Nothing listens on the network.
- Claude and Revit/AutoCAD must run at the same permission level; a program started as administrator cannot be reached from a normal Claude, and the other way round.
- C# scripts run with the user's Windows rights inside Revit or AutoCAD.

| What | Where |
| --- | --- |
| MCP server | `%LOCALAPPDATA%\AutodeskMcp\server\AutodeskMcp.Server.exe` |
| Revit add-in | `%APPDATA%\Autodesk\Revit\Addins\<year>\AutodeskMcp.addin` and `AutodeskMcp\` |
| AutoCAD bundle | `%APPDATA%\Autodesk\ApplicationPlugins\AutodeskMcp.bundle` (one bundle for all years) |
| Policy | `%LOCALAPPDATA%\AutodeskMcp\config.json` |
| Factory rules for the AutoCAD prefab tools (since 1.1.0) | `%LOCALAPPDATA%\AutodeskMcp\prefab-rules.json`. You create it: start from the [example](../deploy/prefab-rules.example.json) and have the factory replace its values, which are invented |
| Running programs | `%LOCALAPPDATA%\AutodeskMcp\instances\` (one file per open Revit/AutoCAD) |
| Logs | `%LOCALAPPDATA%\AutodeskMcp\logs\` |

Source code, issues and releases: [github.com/s81/Autodesk--mcp](https://github.com/s81/Autodesk--mcp).

---

<a id="arabic"></a>

<div dir="rtl" lang="ar">

# دليل استخدام Autodesk MCP

آخر تحديث: 2026-12-30 (الإصدار 1.1.1)

يتيح Autodesk MCP لـ Claude أن يقرأ ويعدّل نموذج Revit أو رسم AutoCAD المفتوح على جهازك، بطلبات بلغة عادية. الجزء الأول للمستخدمين يوميًا، والجزء الثاني لفريق تقنية المعلومات الذي يقوم بالتثبيت. أسماء القوائم والأوامر مكتوبة بالإنجليزية كما تظهر في البرامج.

## الجزء الأول — للمستخدمين

### ماذا يفعل

يعمل Claude على الملف المفتوح في Revit أو AutoCAD من إصدار 2022 إلى 2027 على الجهاز نفسه. لا يُرسَل أي شيء عبر الشبكة إلى Revit أو AutoCAD، ولا يستطيع Claude أن يفعل إلا ما تسمح به الأدوات التالية.

| المجال | Revit | AutoCAD |
| --- | --- | --- |
| القراءة | بيانات المشروع، المستويات (Levels)، المناظر (Views)، العناصر ومعاملاتها (Parameters)، التحديد الحالي، بيانات الجداول (Schedules)؛ ومنذ الإصدار 0.5.0 أيضًا العائلات (Families) مع تدقيقها، والنماذج المرتبطة (Links) وحصر الكميات؛ ومنذ الإصدار 0.7.0 أيضًا تحذيرات النموذج (Warnings) وإحصاءاته، وفحص سلامة النموذج، وفحص المعاملات الفارغة | بيانات الرسم، الطبقات (Layers)، الكائنات وخصائصها، البلوكات (Blocks) |
| التعديل | تعبئة المعاملات، إنشاء الجدران، حذف العناصر، تغيير التحديد؛ ومنذ الإصدار 0.5.0 أيضًا إنشاء المناظر واللوحات، ووضع المناظر على اللوحات، ووضع الوسوم (Tags) على العناصر، وتحميل العائلات، وإعادة تحميل النماذج المرتبطة، وإنشاء الجداول؛ ومنذ الإصدار 0.7.0 أيضًا إنشاء المستويات والمحاور (Grids) والغرف والأبواب والنوافذ والأثاث (من العائلات المحمّلة) والأرضيات والأسقف والجسور (Beams) والأبعاد (Dimensions) | إنشاء الطبقات، رسم الخطوط والخطوط المتعددة والأقواس والدوائر والنصوص، نقل الكائنات أو تعديلها، إدراج البلوكات، تنفيذ الأوامر؛ ومنذ الإصدار 0.5.0 أيضًا الأبعاد (Dimensions) وأسهم الملاحظات (Multileaders) والجداول وتعديل سمات البلوكات (Attributes) وتفكيك البلوكات (Explode) |
| التصدير (منذ الإصدار 0.5.0) | PDF وDWG من المناظر واللوحات (Sheets)، وIFC، وNavisworks (NWC، منذ 0.8.0)، والجداول بصيغة CSV أو Excel (XLSX) | PDF من الـ Layouts، ونسخة DWG (بصيغة أقدم اختياريًا) |
| متقدم | تشغيل سكربت C# قصير لأي مهمة أخرى | تشغيل سكربت C# قصير لأي مهمة أخرى |

تُحفظ الملفات المصدَّرة في **Documents\AutodeskMcp Exports** (يمكن لفريق تقنية المعلومات اختيار مجلد آخر). لا يُستبدَل أي ملف موجود: الاسم المستخدَم يُضاف إليه " (2)".

لا يمكن تحميل العائلات إلا من **Documents\AutodeskMcp Families** ومن مجلدات مكتبة Revit نفسها (يمكن لفريق تقنية المعلومات اختيار مجلدات أخرى). العائلة الموجودة في المشروع تبقى كما هي ما لم تطلب استبدالها. إعادة تحميل نموذج مرتبط **لا يمكن التراجع عنها**.

يعمل أيضًا في البرامج المبنية على AutoCAD مثل Civil 3D وAdvance Steel، لكنه لا يعمل في AutoCAD LT.

### قبل أن تبدأ

يقوم فريق تقنية المعلومات بالتثبيت مرة واحدة لكل جهاز (الجزء الثاني). بعد ذلك، في كل مرة:

1. شغّل Revit أو AutoCAD **بشكل عادي** من قائمة ابدأ أو سطح المكتب، وليس باختيار "Run as administrator". يجب أن يعمل Claude وRevit/AutoCAD بالطريقة نفسها، وإلا لن يتمكنا من الاتصال.
2. افتح المشروع أو الرسم الذي تريد العمل عليه.
3. افتح Claude Desktop.
4. تحقق اختياري: اطلب من Claude *"List my running Autodesk instances."* يجب أن يظهر برنامجك مع `reachable: true`.

يمكنك فتح Revit وAutoCAD في الوقت نفسه. إذا كانت هناك نسختان مفتوحتان من البرنامج نفسه، سيسألك Claude أيهما تقصد.

### كيف تطلب من Claude

اكتب ما تريده بكلمات عادية، بالعربية أو الإنجليزية. اذكر اسم البرنامج إذا كان الاثنان مفتوحين، وحدّد الوحدات أو المستويات أو الطبقات أو أرقام العناصر عند الحاجة.

| المهمة | مثال على الطلب |
| --- | --- |
| العدّ والسرد | "كم بابًا في Level 2؟ اسردها مع النوع والـ Mark." |
| فحص البيانات | "ما الجدران التي معامل Fire Rating فيها فارغ؟" |
| تعبئة المعاملات | "اكتب 'Phase 2' في Comments للعناصر المحددة." |
| الجداول | "اعرض بيانات Door Schedule." |
| التصدير | "صدّر اللوحتين A101 وA102 في ملف PDF واحد." / "احفظ Door Schedule كملف Excel." |
| النمذجة | "أنشئ جدارًا في Level 1 من 0,0 إلى 6000,0 ملم بارتفاع 3000 ملم." |
| سلامة النموذج | "افحص سلامة النموذج." / "اسرد تحذيرات النموذج." / "ما الأبواب التي معامل Fire Rating فيها فارغ؟" |
| إنشاء العناصر | "أضف Level 3 على ارتفاع 9 م." / "ضع بابًا مفردًا في أقرب جدار إلى النقطة 2000,0 في Level 1." / "أنشئ أرضية 6 م × 4 م في Level 1." |
| الأبعاد | "ضع بُعدًا بين المحورين A وB في مسقط Level 1." |
| المناظر واللوحات | "أنشئ اللوحة A101 باسم 'Ground Floor' وضع مسقط Level 1 في وسطها." |
| العائلات | "دقّق العائلات في هذا المشروع." / "حمّل عائلة الباب المفرد من مجلد العائلات." |
| النماذج المرتبطة | "ما الروابط غير المحمّلة؟" / "اسرد المستويات في الرابط الإنشائي." |
| الوسوم (Tags) | "ضع وسومًا على كل الأبواب والغرف في مسقط Level 1." |
| طبقات AutoCAD | "أنشئ طبقة A-ANNO-DIMS باللون الأصفر." |
| الرسم في AutoCAD | "على الطبقة S-STEEL ارسم مستطيلًا من 0,0 إلى 300,150." |
| الكميات | "احصر مساحات وأحجام الجدران حسب المستوى بالمتر المربع." / "أنشئ جدول حصر مواد للأرضيات." |
| التوضيح في AutoCAD | "ضع بُعدًا على خط الجدار هذا." / "أضف سهم ملاحظة نصه 'See detail 5'." / "ارسم هذه القائمة كجدول." |
| البلوكات في AutoCAD | "غيّر REV إلى B في كل بلوكات العنوان." / "فكّك البلوك المحدد." |
| التعديل في AutoCAD | "انقل كل ما على الطبقة TEMP بمقدار 500,0." |
| أي شيء آخر | "باستخدام C#، اسرد كل أنواع العائلات (Family Types) في المشروع مع عدد النسخ من كل نوع." |

نصائح:

- اطلب من Claude أن **يعرض أولًا** قبل أي تغيير كبير: *"اسرد الجدران التي ستغيّرها، لكن لا تغيّرها الآن."*
- في طلبات C#، أضف *"بدون حفظ التغييرات"* (without committing) عندما تريد قراءة البيانات فقط.
- إذا اختار Claude عنصرًا خاطئًا، أعطه رقم العنصر (Element ID في Revit) أو الـ Handle (في AutoCAD).

### المهارات (Skills): سير عمل جاهز

تعلّم المهارات Claude كيف ينفّذ المهام الشائعة بأمان، مثل تدقيق النموذج، وحصر الكميات، وتصدير الجداول، والتعديل الجماعي للمعاملات، وتنظيف الرسم، والتحقق من معايير الطبقات. لا تحتاج إلى ذكر اسم المهارة: اطلب المهمة وسيستخدم Claude المهارة المناسبة. كل مهارة تغيّر شيئًا تعرض معاينة أولًا وتنتظر موافقتك، ما لم تكن قد طلبت منه المتابعة مسبقًا. أما الحذف ونقل البيانات من Revit إلى AutoCAD فيتطلبان موافقتك دائمًا. تعمل سكربتات C# دون معاينة أو سؤال، إلا إذا كانت تحذف شيئًا أو تستبدله.

| قل | المهارة المستخدمة |
| --- | --- |
| "دقّق نموذج Revit" | `revit-model-audit` (قراءة فقط) |
| "عُدّ الأبواب في كل مستوى" | `revit-quantity-takeoff` (قراءة فقط) |
| "اعرض جدول الأبواب بصيغة CSV" | `revit-schedule-export` (لا تغيّر النموذج إلا لإنشاء جدول) |
| "اكتب 'Phase 2' في Comments للعناصر المحددة" | `revit-parameter-bulk-edit` |
| "ارسم غرفة 6 م × 4 م في Level 1" | `revit-walls-from-description` |
| "قارن طبقاتي بمعيار AIA" | `autocad-layer-standards` |
| "نظّف هذا الرسم" | `autocad-drawing-cleanup` |
| "أدرج هذا البلوك في هذه النقاط" | `autocad-block-placement` |
| "هل يطابق رسم الكرفان عرض السعر؟" | `autocad-prefab-panels` |
| "ضع أسماء المستويات من Revit على الرسم" | `revit-to-autocad-handoff` |
| "لا يعمل" | `autodesk-troubleshooting` |

القائمة الكاملة، مع شرح كل مهارة ومسرد المصطلحات، في [مسرد المهارات](SKILLS_GLOSSARY.md) (بالإنجليزية).

**تثبيت المهارات (مرة واحدة لكل جهاز):** تجدها في `AutodeskMcp-Skills-v<version>.zip` في صفحة الإصدار. Claude Code: فكّ الضغط بحيث تكون كل مهارة في `%USERPROFILE%\.claude\skills\<skill-name>\SKILL.md`. Claude Desktop: اضغط مجلد مهارة واحدة في كل مرة وأضفه من **Settings → Skills**. تثبيت الإضافة (extension) لا يثبّت المهارات تلقائيًا. أعد تشغيل Claude بعد ذلك.

### الأمان والتراجع

- **طلبات السماح:** يستأذنك Claude قبل استخدام أي أداة. اقرأ ما سيفعله، ثم اضغط **Allow** للسماح أو **Deny** للرفض. دقّق جيدًا في طلبات الحذف وسكربتات C#.
- **التراجع:** كل تغيير يتم بأداة تعديل مخصصة (مثل تعبئة المعاملات أو إنشاء الجدران أو رسم الكائنات) هو خطوة واحدة في سجل البرنامج. اضغط **Ctrl+Z** في Revit أو AutoCAD للتراجع عنه. هذا غير مضمون مع أوامر AutoCAD أو سكربتات C#: فقد تحتاج إلى عدة خطوات تراجع، وبعض الآثار، مثل كتابة ملف، لا يمكن التراجع عنها بهذه الطريقة. احفظ الملف قبل السماح بها.
- **اعمل على نسخ** أثناء تعلّم الأداة، واحفظ الملف قبل التغييرات الكبيرة.
- **لا يُنفَّذ شيء وأنت مشغول:** إذا كانت نافذة حوار مفتوحة (Revit) أو أمر قيد التنفيذ (AutoCAD)، ينتظر Claude أو يُبلغك بأن البرنامج مشغول. الطلبات التي تبقى منتظرة بعد انتهاء مدة الانتظار (دقيقتان افتراضيًا) تُلغى ولا تُنفَّذ أبدًا.
- **سكربتات C#** تعمل داخل Revit أو AutoCAD بصلاحيات حسابك في Windows. يشغّلها Claude دون عرض الكود أو سؤالك أولًا، إلا عند حذف شيء أو استبداله؛ اطلب الكود إذا أردت رؤيته. قد يعرض تطبيق Claude طلب السماح (**Allow**) الخاص به. يستطيع فريق تقنية المعلومات إيقافها (الجزء الثاني).
- **أنت فقط:** الاتصال يقبل حسابك في Windows على هذا الجهاز فقط، ولا يستمع أي شيء على الشبكة.

### حل المشكلات

| ما تراه | السبب المحتمل | ماذا تفعل |
| --- | --- | --- |
| لا توجد أدوات Autodesk في Claude | كان Claude مفتوحًا أثناء التثبيت | أغلق Claude بالكامل (أيقونة شريط المهام ← Quit) ثم افتحه من جديد |
| "No running revit/autocad instance with the Autodesk MCP add-in was found" | لم تُحمَّل الإضافة، أو شُغِّل البرنامج قبل التثبيت | أغلق Revit/AutoCAD وأعد تشغيله، واختر **Always Load** إذا ظهر السؤال، ثم أبلغ فريق تقنية المعلومات |
| البرنامج ظاهر لكن `reachable: false`، أو رسالة "not owned by the current user" | أحد البرنامجين يعمل كمسؤول (administrator) والآخر لا | شغّل الاثنين بشكل عادي، وليس بـ "Run as administrator" |
| "busy" أو انتهاء المهلة | نافذة حوار مفتوحة أو أمر قيد التنفيذ | أغلق النافذة أو اضغط **Esc**، ثم اطلب من جديد |
| "… modifications are disabled" | أوقف فريق تقنية المعلومات التعديلات على هذا الجهاز | الاستخدام للقراءة فقط؛ اطلب من فريق تقنية المعلومات إذا احتجت للتعديل |
| يقول Claude إن ناتج الأداة أكبر من اللازم | الرد أكبر مما يقبله تطبيق Claude | اطلب بيانات أقل، أو اطلب من فريق تقنية المعلومات خفض الحد الأقصى لحجم الرد (الجزء الثاني) |
| "Code execution is disabled" | أوقف فريق تقنية المعلومات سكربتات C# وإدخال أوامر AutoCAD | اطلب النتيجة بدونهما، أو اكتب أمر AutoCAD بنفسك، أو راجع فريق تقنية المعلومات |
| تغيّر عنصر خاطئ | الطلب كان غير واضح | اضغط **Ctrl+Z**، ثم أعد الطلب مع رقم العنصر أو الـ Handle |
| ظهور "problems" في addinSetup (الإضافة فقط) | كان Revit/AutoCAD مفتوحًا، فكان ملف الإضافة مستخدمًا | أغلق Revit/AutoCAD، وأغلق Claude وافتحه من جديد، ثم شغّل Revit/AutoCAD |

ما زالت المشكلة قائمة؟ أرسل إلى فريق تقنية المعلومات وقت حدوثها، ورسالة Claude كما هي، وأحدث ملف سجل من `%LOCALAPPDATA%\AutodeskMcp\logs`.

## الجزء الثاني — لفريق تقنية المعلومات

### المتطلبات والإصدارات المدعومة

- Windows 10 أو 11 بنظام 64-bit. لا تحتاج إلى صلاحيات مسؤول ولا إلى تثبيت .NET منفصل؛ كل شيء يُثبَّت لكل مستخدم على حدة.
- Claude Desktop أو Claude Code على الجهاز نفسه، مع تسجيل الدخول.
- إصدارات Revit وAutoCAD التالية. جُرّبت الأدوات فعليًا على Revit 2024 و2026 وعلى AutoCAD 2024 و2026 و2027، وليس كل أداة أو حالة؛ أما السنوات الأخرى فقد بُنيت ولم تُشغَّل.

| السنة | بيئة تشغيل إضافة Revit | إصدار AutoCAD | بيئة تشغيل إضافة AutoCAD |
| --- | --- | --- | --- |
| 2027 | .NET 10 | R26.0 | .NET 10 |
| 2026 | .NET 8 | R25.1 | .NET 8 |
| 2025 | .NET 8 | R25.0 | .NET 8 |
| 2024 | .NET Framework 4.8 | R24.3 | .NET Framework 4.8 |
| 2023 | .NET Framework 4.8 | R24.2 | .NET Framework 4.8 |
| 2022 | .NET Framework 4.8 | R24.1 | .NET Framework 4.8 |

التنزيل من [أحدث إصدار](https://github.com/s81/Autodesk--mcp/releases/latest): **`AutodeskMcp-v<version>.mcpb`** (إضافة Claude Desktop، الأسهل) أو **`AutodeskMcp-All-v<version>.zip`** (سكربت التثبيت). الـ Checksums موجودة في `SHA256SUMS.txt`.

### التثبيت والربط بـ Claude والتحديث والإزالة

**الأسهل: إضافة Claude Desktop بصيغة .mcpb.** تثبّت خادم MCP والإضافات في خطوة واحدة، دون zip أو PowerShell أو تعديل ملف الإعداد.

1. أغلق Revit وAutoCAD.
2. نزّل **`AutodeskMcp-v<version>.mcpb`**.
3. في Claude Desktop افتح **Settings ← Desktop app ← Manage** (بجانب Extensions؛ أو **Settings ← Extensions** في الإصدارات الأقدم) ← **Advanced settings** ← **Install Extension…**، واختر الملف واتبع الخطوات. الإضافة غير موقّعة رقميًا بعد، لذا قد يظهر تحذير.
4. في إعدادات الإضافة اختر تثبيت إضافات Revit/AutoCAD (**Install Revit/AutoCAD add-ins**، مفعّل افتراضيًا؛ أوقفه فقط إذا كان فريق تقنية المعلومات يثبّتها بطريقة أخرى)، والسماح بالتعديلات وبسكربتات C#، ومدة الانتظار. تُكتب القيم الثلاث الأخيرة في `config.json` (أدناه).
5. شغّل Revit/AutoCAD. ما دام خيار **Install Revit/AutoCAD add-ins** مفعّلًا، ففي كل مرة يشغّل فيها Claude الإضافة، تنسخ الإضافات لكل سنة مثبّتة في `C:\Program Files\Autodesk`، وتنسخ الملفات المتغيرة فقط. اطلب من Claude *"List my running Autodesk instances."*: يُظهر `addinSetup` ما تم تثبيته وأي `problems` (مثل ملف DLL مستخدم لأن Revit كان مفتوحًا: أغلقه وأعد تشغيل Claude).

للتحديث، ثبّت ملف .mcpb الجديد بالطريقة نفسها. إزالة الإضافة من Claude لا تزيل إضافات Revit/AutoCAD؛ استخدم `install.ps1 -Uninstall` من ملف zip لذلك. استخدم طريقة واحدة فقط على كل جهاز: الإضافة أو سكربت التثبيت أدناه.

**البديل: ملف zip وسكربت التثبيت.**

التثبيت، مع تسجيل الدخول بحساب الشخص الذي سيستخدمه:

1. انقر بزر الفأرة الأيمن على ملف zip ← **Properties** ← فعّل **Unblock** إن ظهر ← **OK**. افعل ذلك قبل فك الضغط؛ فبرامج 2022–2024 قد ترفض ملفات DLL المحظورة.
2. فُكّ الضغط، مثلًا إلى `C:\AutodeskMcp`.
3. أغلق Revit وAutoCAD.
4. في شريط العنوان للمجلد اكتب `powershell` واضغط Enter، ثم شغّل:

```powershell
powershell -ExecutionPolicy Bypass -File scripts\install.ps1
```

بدون خيارات، يثبّت لكل إصدارات Revit وAutoCAD الموجودة في `C:\Program Files\Autodesk`. للاختيار أضف سنة واحدة في كل مرة، مثل `-RevitYears 2024` أو `-AutoCADYears 2026`، أو تجاوز برنامجًا بـ `-SkipRevit` أو `-SkipAutoCAD`.

الربط بـ Claude Desktop: افتح **Settings ← Developer ← Edit Config** وأضف التالي إلى `claude_desktop_config.json` (استبدل `<user>` باسم مستخدم Windows؛ يطبع برنامج التثبيت المسار الدقيق):

```json
{
  "mcpServers": {
    "autodesk": { "command": "C:\\Users\\<user>\\AppData\\Local\\AutodeskMcp\\server\\AutodeskMcp.Server.exe" }
  }
}
```

ثم أغلق Claude بالكامل (أيقونة شريط المهام ← Quit) وافتحه من جديد. لـ Claude Code، شغّل سطر `claude mcp add autodesk -- "…\AutodeskMcp.Server.exe"` الذي يطبعه برنامج التثبيت.

التحديث: نزّل ملف zip الجديد، وفعّل Unblock وفُكّ الضغط، وأغلق Revit وAutoCAD وClaude، ثم شغّل أمر التثبيت نفسه. لا يتغير إعداد Claude.

الإزالة:

```powershell
powershell -ExecutionPolicy Bypass -File scripts\install.ps1 -Uninstall
```

ثم احذف إدخال `autodesk` من إعداد Claude. تبقى الإعدادات والسجلات في `%LOCALAPPDATA%\AutodeskMcp` حتى تحذف هذا المجلد.

### الإعدادات والأمان وأماكن الملفات

السياسة محفوظة في `%LOCALAPPDATA%\AutodeskMcp\config.json`. أنشئ الملف إن لم يكن موجودًا؛ يقرؤه Revit وAutoCAD عند التشغيل، لذا أعد تشغيلهما بعد أي تغيير. الإضافة هي التي تطبّق السياسة، فلا يستطيع Claude تجاوزها. إذا كان الملف موجودًا ولا يمكن قراءته (بسبب خطأ كتابي مثلًا)، تُوقَف التعديلات والسكربتات حتى تصلحه أو تحذفه.

مع إضافة Claude Desktop، غيّر `allowModifications` و`allowCodeExecution` و`mainThreadTimeoutSeconds` ومجلد التصدير ومجلدات العائلات من إعدادات الإضافة بدلًا من ذلك: فهي تكتبها في هذا الملف في كل مرة يبدأ فيها Claude، فتُستبدَل أي تعديلات يدوية على هذه المفاتيح. (ترك إعداد المجلد فارغًا في الإضافة يُبقي القيمة الموجودة في الملف.)

```json
{
  "enabled": true,
  "allowModifications": true,
  "allowCodeExecution": true,
  "mainThreadTimeoutSeconds": 120,
  "exportFolder": "",
  "familyFolders": "",
  "confirmSaveAndSync": true
}
```

| الإعداد | الافتراضي | الأثر عند التغيير |
| --- | --- | --- |
| `familyFolders` (منذ 0.5.0) | فارغ: `Documents\AutodeskMcp Families` ومجلدات مكتبة Revit | مسارات كاملة مفصولة بـ `;`: المجلدات الوحيدة التي يمكن تحميل العائلات منها |
| `exportFolder` (منذ 0.5.0) | فارغ: `Documents\AutodeskMcp Exports` | مسار كامل (محلي أو مجلد شبكة): المجلد الوحيد الذي تكتب فيه أدوات التصدير. يعمل التصدير أيضًا عند إيقاف التعديلات |
| `confirmSaveAndSync` (منذ 0.8.0) | true | true: يعرض Revit نافذة نعم/لا قبل أن تعمل `revit_save_document` و`revit_sync_with_central`، ولا يستطيع الإجابة عنها إلا أنت. false: تعملان دون سؤال (وتحتاجان إلى `allowModifications`) |
| `enabled` | true | false: لا تقبل الإضافة أي اتصال |
| `allowModifications` | true | false: قراءة فقط؛ تُرفض كل أداة تغيّر النموذج أو الرسم |
| `allowCodeExecution` | true | false: تُرفض سكربتات C#، وكذلك (منذ 0.5.0) الأداة `autocad_send_command` لأنها تستطيع تشغيل AutoLISP |
| `mainThreadTimeoutSeconds` | 120 | مدة انتظار الطلب لبرنامج مشغول قبل إلغائه (لا يُنفَّذ متأخرًا أبدًا) |

بداية آمنة لمعظم المستخدمين هي `allowCodeExecution: false`؛ فعّلها لمن يحتاج السكربتات. ولمراجعة أمنية توجد [مذكرة الأمان والخصوصية](SECURITY_PRIVACY.md) في صفحة واحدة (بالإنجليزية).

هناك إعدادان آخران (منذ 0.5.0) يخصّان الخادم لا ملف `config.json`. اضبطهما في إعدادات الإضافة (extension) أو كمتغيرات بيئة للخادم، ثم أعد تشغيل Claude:

| الإعداد | الافتراضي | الأثر عند التغيير |
| --- | --- | --- |
| مجموعات الأدوات (`AUTODESK_MCP_TOOLSETS`) | `all` | يعرض على Claude بعض مجموعات الأدوات فقط لتوفير سياق المحادثة. القيم مفصولة بفواصل: `revit`، `autocad`، `revit-core`، `revit-model`، `revit-docs`، `revit-families`، `autocad-core`، `autocad-annotation`، `autocad-prefab`، `export`، `scripts`. يستطيع Claude إضافة مجموعة أثناء المحادثة، لذلك هذا **ليس** إعدادًا أمنيًا |
| الحد الأقصى لحجم الرد (`AUTODESK_MCP_MAX_RESPONSE_CHARS`) | 48000 حرف | تُختصر الردود الأطول ويُذكر ذلك فيها، ثم يقرأ Claude الباقي على صفحات |

الأمان:

- الاتصال عبر Named Pipe محلي يقبل مستخدم Windows الحالي فقط، وكل طلب يحمل رمزًا عشوائيًا بطول 256-bit محفوظًا في ملف المستخدم. لا يستمع أي شيء على الشبكة.
- يجب أن يعمل Claude وRevit/AutoCAD بمستوى الصلاحيات نفسه؛ البرنامج الذي يعمل كمسؤول لا يمكن الوصول إليه من Claude يعمل بشكل عادي، والعكس صحيح.
- سكربتات C# تعمل بصلاحيات المستخدم في Windows داخل Revit أو AutoCAD.

| العنصر | المكان |
| --- | --- |
| خادم MCP | `%LOCALAPPDATA%\AutodeskMcp\server\AutodeskMcp.Server.exe` |
| إضافة Revit | `%APPDATA%\Autodesk\Revit\Addins\<year>\AutodeskMcp.addin` و `AutodeskMcp\` |
| حزمة AutoCAD | `%APPDATA%\Autodesk\ApplicationPlugins\AutodeskMcp.bundle` (حزمة واحدة لكل السنوات) |
| السياسة | `%LOCALAPPDATA%\AutodeskMcp\config.json` |
| قواعد المصنع لأدوات الألواح الجاهزة في AutoCAD (منذ 1.1.0) | `%LOCALAPPDATA%\AutodeskMcp\prefab-rules.json`. تنشئه أنت: ابدأ من [المثال](../deploy/prefab-rules.example.json) واطلب من المصنع استبدال قيمه لأنها غير حقيقية |
| البرامج المفتوحة | `%LOCALAPPDATA%\AutodeskMcp\instances\` (ملف لكل Revit/AutoCAD مفتوح) |
| السجلات | `%LOCALAPPDATA%\AutodeskMcp\logs\` |

الشيفرة المصدرية والمشكلات والإصدارات: [github.com/s81/Autodesk--mcp](https://github.com/s81/Autodesk--mcp).

</div>
