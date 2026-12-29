# คู่มือแก้ไขโปรแกรม

ที่มาและขอบเขตอยู่ใน [design.md](design.md)

## ข้อมูลไหลอย่างไร
`GameWindow.Capture` จับภาพ → `PanelReader` อ่านชื่อและจำนวน → `ScanSession` รวมหลายเฟรม → `PriceService` ใส่ราคา → `MainWindow` แสดงตาราง

| ไฟล์ | หน้าที่ |
|---|---|
| `src/Core/Frame.cs` | ภาพหนึ่งเฟรม ตัดและขยายภาพให้ OCR |
| `src/Core/PanelReader.cs` | ตำแหน่งลิสต์บนจอ ใช้ Windows OCR อ่านชื่อ |
| `src/Core/DigitReader.cs`, `digits.json` | อ่านจำนวนโดยเทียบกับรูปตัวเลขของเกม |
| `src/Core/NameMatcher.cs` | จับคู่ข้อความ OCR กับชื่อใน poe.ninja |
| `src/Core/ScanSession.cs` | รวมรายการซ้ำและเลือกจำนวนที่น่าเชื่อที่สุด |
| `src/Core/PriceService.cs` | ดึงราคา เก็บ cache 10 นาที |
| `src/App/GameWindow.cs` | จับภาพเกมและส่งล้อเมาส์ เป็นไฟล์เดียวที่แตะเกม |
| `src/App/MainWindow.*`, `Row.cs` | หน้าต่าง ปุ่มลัด การตั้งค่า |
| `tools/LearnDigits` | เพิ่มรูปตัวเลขจากภาพที่อ่านผิด |

## ทดสอบ
ใน Git Bash (build ครั้งเดียวแล้วรันเทสต์ 3 กลุ่มพร้อมกัน):
```bash
sh tests/run.sh
```
หรือใน PowerShell: `dotnet test tests/Tests.csproj`

ดูหน้าต่างด้วยภาพนิ่งโดยไม่ต้องเปิดเกม (ใส่ `--shot out.png` ต่อท้ายเพื่อบันทึกหน้าตาแล้วปิดเอง):
```powershell
.\app\PoE2CurrencyScanner.exe --image tests\fixtures\owned.png
```

## งานที่น่าจะเจอ

### อ่านจำนวนผิด
แคปจอเต็ม 1920x1080 ตอนที่เห็นรายการนั้น แล้วบอกจำนวนจริง คำสั่งนี้แสดงผลให้ดูก่อน ยังไม่บันทึก:
```powershell
dotnet run --project tools/LearnDigits -- shot.png "Vaal Orb" 67
```
ถ้ารูปตัวเลขที่พิมพ์ออกมาตรงกับจำนวนจริง ใส่ที่เก็บไฟล์ต่อท้ายเพื่อบันทึก แล้วรันเทสต์และ build ใหม่:
```powershell
dotnet run --project tools/LearnDigits -- shot.png "Vaal Orb" 67 src/Core/digits.json
```
เลข **6** และ **7** มีตัวอย่างอย่างละรูปเดียว ควรเพิ่มก่อน

### เกมเปลี่ยนหน้าตา หรืออยากรองรับจออื่น
- ตำแหน่งอยู่ที่ค่าคงที่ต้นไฟล์ `PanelReader.cs`: `ListLeft/Top/Right/Bottom`, `IconX` (ขอบซ้ายไอคอน 3 คอลัมน์), `TextOffset`, `TextWidth`, `CellHeight` และกรอบหัวข้อใน `ReadAsync`
- รูปใน `digits.json` เป็นขนาดของจอ 1080p จออื่นต้องย่อภาพให้เป็น 1920x1080 ก่อน หรือทำรูปชุดใหม่
- ขนาดจอถูกเช็คสองที่: `PanelReader.ReadAsync` และ `MainWindow.ToggleScan`

### ลีกใหม่
เลือกลีกในโปรแกรมได้เลย รายชื่อดึงจาก poe.ninja ค่าเริ่มต้นอยู่ที่ `Settings.League` ใน `MainWindow.xaml.cs`

### ของหมวดใหม่ขึ้นว่า "ไม่มีราคา"
เพิ่มชื่อหมวดใน `PriceService.Categories` ชื่อต้องตรงกับค่า `type` ของ API:
`https://poe.ninja/poe2/api/economy/exchange/current/overview?league=<ลีก>&type=<หมวด>`
ชื่อผิดจะได้คำตอบเปล่า ไม่ใช่ error API นี้ไม่มีเอกสารทางการ จึงอาจเปลี่ยนได้

### เปลี่ยนปุ่มลัด
ปิดโปรแกรม แก้ `Hotkey` ใน `app/data/settings.json` เป็น F1-F11 (ไฟล์เกิดหลังเปลี่ยนการตั้งค่าใดๆ ครั้งแรก)

### ปรับความไวของตัวอ่านเลข
ค่าคงที่ใน `DigitReader.cs`: `Accept` ต่ำสุดที่ยอมรับ, `SureScore` ต่ำกว่านี้ขึ้นสีเหลือง, `Suspicious` ใช้จับว่าอ่านไม่ครบหลัก

## กฎที่ควรรักษา
- ไม่คลิก ไม่กดคีย์ และไม่ขยับเมาส์ในเกม ล้อเมาส์ส่งได้เฉพาะเมื่อผู้ใช้เปิดไว้ เกมอยู่หน้าสุด และเมาส์อยู่บนลิสต์
- ไม่มั่นใจต้องขึ้นสีเหลือง และรายการที่ไม่มีราคาต้องยังแสดง
- repo นี้เป็น public ก่อนเพิ่มภาพทดสอบ ให้ถมดำชื่อผู้เล่นและทุกอย่างนอกกรอบลิสต์

## ยังไม่ได้ทดสอบ
- การสแกนและเลื่อนอัตโนมัติในเกมจริง (ทดสอบกับภาพนิ่งภาพเดียวเท่านั้น)
- จำนวนตั้งแต่ 1,000 ขึ้นไป เพราะยังไม่เห็นว่าเกมเขียนแบบไหน
