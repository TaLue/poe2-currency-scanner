# PoE2 Currency Scanner

โปรแกรม Windows ที่อ่านหน้า **I Have > Owned** ของ Currency Exchange ใน Path of Exile 2 แล้วบอกว่า currency ที่มีแลกเป็น ex / chaos / divine ได้เท่าไร เรียงจากมูลค่ามากไปน้อย

![ตารางผลลัพธ์](docs/screenshot.png)

## สิ่งที่ต้องมี
- Windows 10 (2004 ขึ้นไป) หรือ 11 ที่มี OCR ภาษาอังกฤษ (en-US)
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) ขึ้นไป สำหรับ build และ .NET 8 Desktop Runtime สำหรับเปิดโปรแกรม
- เกมภาษาอังกฤษ แบบ Windowed Fullscreen ขนาด 1920x1080

## Build และเปิด
```powershell
dotnet publish src/App/App.csproj -c Release -o app
```
```powershell
.\app\PoE2CurrencyScanner.exe
```
ปิดโปรแกรมก่อน build ใหม่ทุกครั้ง ไม่งั้นไฟล์จะถูกล็อก

## วิธีใช้
1. เปิดหน้า I Have > Owned แล้วเลื่อนไปบนสุด
2. กด **F8** แล้วเลื่อนลงช้าๆ จนสุด
3. กด **F8** อีกครั้งเพื่อดูตาราง

- แถบเลื่อน 0-50 chaos ใช้ซ่อนรายการมูลค่าต่ำ ที่ 0 คือแสดงทั้งหมด
- ช่องสีเหลืองคือจำนวนที่โปรแกรมไม่มั่นใจ ดับเบิลคลิกเพื่อแก้
- "ซื้อขายน้อย" คือมีการซื้อขายต่ำกว่า 5 div ราคาอาจไม่ตรงกับที่แลกได้จริง
- "เลื่อนลิสต์ให้อัตโนมัติ" ต้องวางเมาส์ค้างบนลิสต์ โปรแกรมหยุดเองเมื่อสุด

## ข้อควรระวัง
โปรแกรมอ่านจากภาพหน้าจอ ไม่อ่านหน่วยความจำ ไม่คลิก และไม่กดคีย์ในเกม แต่ตัวเลือกเลื่อนอัตโนมัติ (ปิดไว้แต่แรก) จะส่งล้อเมาส์เข้าเกม GGG ไม่รับประกันว่า third-party tool ใดใช้ได้ ผู้ใช้รับความเสี่ยงเอง

ราคามาจาก [poe.ninja](https://poe.ninja) โปรเจกต์นี้ไม่เกี่ยวข้องกับ Grinding Gear Games หรือ poe.ninja

อยากแก้โค้ด อ่าน [docs/DEVELOPMENT.md](docs/DEVELOPMENT.md)
