# Né, parry, né hoàn hảo

**Mục đích:** đánh nhau có nhịp như Sekiro: đọc đòn của địch, đỡ hoặc né đúng lúc thì được thưởng.

## Luật

| Tình huống lúc đòn chạm | Kết quả |
|---|---|
| Đang né, trong 0,15 giây đầu | Né hoàn hảo: không mất máu, để lại bóng mờ, chậm thời gian 0,5 giây, hoàn lại stamina của cú né |
| Đang né, trong 0,3 giây đầu | Không mất máu |
| Vừa bấm chuột phải trong 0,2 giây, mặt hướng về địch | Parry: không mất máu, thanh thế của địch +35 |
| Đang giữ chuột phải, mặt hướng về địch, đủ 20 stamina | Đỡ: không mất máu, mất 20 stamina |
| Còn lại | Mất máu theo sát thương của quái |

- Bóng mờ là bản sao đúng tư thế và vị trí lúc bắt đầu né (kiểu Black Myth: Wukong), mờ dần trong 0,8 giây.
- Đòn tính là trúng theo vị trí bắt đầu né, nên né hoàn hảo vẫn được tính khi đã lướt ra xa.
- Thanh thế đầy (100): địch choáng 2 giây. Không parry thêm trong 3 giây thì thanh thế tụt dần.
- Sóng chấn động và cột sáng chỉ né được, không đỡ hay parry được. Cú đập bị parry thì không tạo sóng.
- Kẻ địch là con quái trong `Monster.cs`. Máu, thanh máu, chết và chơi lại màn nằm trong `PlayerStats.cs`.

## Combo 5 đòn

Bấm chuột trái liên tục: chém ngang, chém chéo, vung ngược, hất lên, bổ hai tay. Mỗi đòn có một hệ số `power` (1, 1, 1, 1,2, 2) nhân vào sát thương, độ khựng hình, rung camera, số tia lửa và độ dài vệt kiếm.

- Mỗi đòn tốn 10 stamina (trước là 15) để đánh hết chuỗi mà vẫn còn sức né.
- Khựng hình dùng `Time.timeScale`. Hiệu ứng khác đổi tốc độ game trong lúc khựng thì được giữ nguyên.

## Không làm đợt này

Bước né nhanh kiểu Sekiro, chống bấm parry liên tục.

## Cách làm

- **Đã chọn:** quái gọi một hàm duy nhất trên người chơi lúc đòn chạm (`PlayerDefense.ReceiveHit`), hàm đó xét bảng luật ở trên. Mốc thời gian nằm một chỗ, dễ chỉnh trong Inspector.
- **Không chọn:** collider gắn trên kiếm. Chính xác hơn về hình, nhưng phải đồng bộ vật lý với animation và khó chỉnh mốc 0,15 giây.

## Việc

1. `PlayerDefense`: đỡ, parry, né hoàn hảo; phần xét luật là hàm `Judge`, có test trong `PlayerDefenseTests`.
2. `AfterImage`: chụp tư thế lúc bắt đầu né, vẽ bóng mờ khi né hoàn hảo.
3. Animator: thêm layer thân trên (đỡ, parry, trúng đòn) để chân vẫn chạy được khi đỡ.
4. `Monster`: đòn chạm người chơi đi qua `PlayerDefense`; thêm thanh thế và choáng. `PlayerStats.TakeDamage` bỏ dòng miễn đòn suốt cú né.
5. Gắn vào `Player.prefab`, chạy thử từng dòng trong bảng luật.
