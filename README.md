1. Bạn chọn game nào, và vì sao?

Em chọn game Maze Out vì các asset của có art style khá là đơn giản, có thể làm lại nhanh trong 72h bằng figma hoặc photoshop, giúp tiết kiệm thời gian trong việc playtest và setup scene.
Ngoài ra, các cơ chế của game khá dễ hiểu và đơn giản cho người chơi mới, không cần tutorial phức tạp hay giải thích từng chi tiết, mà vẫn còn nhiều khoảng trống để có thể sáng tạo thêm các cơ chế/ứng dụng mới để tăng độ khó/độ đa dạng của các cơ chế game.

3.  Bạn làm được gì, chưa làm được gì?

Pros:
Theo brief được gửi, project hiện đã có đầy đủ 5 level với độ khó tăng dần, cùng với tool trong Unity để mình place và edit level theo ý muốn cũng như tool để giải puzzle nhanh nhất có thể và check xem puzzle có giải được không (có khả thi hay không).
Project có một phần UI và SFX góp phần cho dự án "đẹp mắt" hơn một chút

Cons:
Hầu hết các script/code backend đều do Claude viết vì hiện tại em đang có khá nhiều deadline liên quan đến các assignment ở trường nên em chưa có cơ hội để thực sự reverse engineer một con game như Maze Out và phải sử dụng Claude để tiết kiệm thời gian viết code cũng như là test code.
Game cũng chưa được polish tốt lắm, các SFX còn thiếu, các icon UI có thể bị mờ hoặc giãn ở một số chỗ do plugin Figma -> Unity vẫn đang trong beta và cá nhân em cũng không có nhiều kinh nghiệm polish UI cho lắm.
Một số cơ chế game cần được test thêm để balance, có thể một số level vẫn khá dễ để vượt.

3. Màn 5 khó hơn màn 1 ở chỗ nào? Bạn tăng độ khó bằng cách nào?

Màn 5 giới thiệu cho người chơi 3 cơ chế mới, cùng với thay đổi 1 luật chơi cũ và thêm 1 luật mới:
- Cơ chế thay đổi ngược chiều mũi tên
- Cơ chế thay đổi góc của mũi tên
- Cơ chế spawn mũi tên ngẫu nhiên ở các ô trống 
- Thay đổi kích cỡ grid của mũi tên
- Thêm luật chơi mới: timer

Từ màn 1, các mũi tên chỉ có 4 hướng: trên, dưới, trái, phải, và màn chơi không có timer, cùng với cỡ grid 7x10 khá nhỏ và dễ hiểu cho người chơi mới.

Ở màn 5, cỡ grid là 25x25, với 8 hướng mũi tên: trên, dưới, trái, phải, nghiêng 45 độ phải, nghiêng 45 độ trái, nghiêng -45 độ phải, nghiêng -45 độ trái.
Khi quá bí, người chơi có thể thay đổi ngược chiều mũi tên, nếu sử dụng đúng, cơ chế này sẽ khiến việc giải đố dễ hơn, khi sử dụng sai, nó sẽ khiến người chơi khó hiểu thêm vì hướng của 1 mũi tên bị đảo ngược và họ phải suy nghĩ lại.
Ngoài ra, còn có timer với thời gian tối đa 6 phút để người chơi suy nghĩ và tìm lời giải.

Tóm tắt lại, ở màn 5, có 4 cơ chế mới layer lên nhau và người chơi phải sử dụng ít nhất 2 cơ chế mới và đồng thời phải thích nghi với một luật chơi mới là timer và phải tiếp cận số lượng mũi tên lớn hơn với grid 25x25.

4. Nếu có thêm 1 tuần, bạn làm gì trước tiên?

Em sẽ playtest lại từng level và sẽ polish lại các yếu tố chưa hoàn thiện.
- Thêm các asset art đầy đủ hơn cho background, hoặc là mũi tên
- Thêm các SFX/BGM để tạo không gian cho người chơi thoải mái hơn
- Playtest -> Phân tích kết quả playtest -> thay đổi thời gian timer, hoặc các luật chơi khác để level khó hơn hoặc dễ hơn một cách hợp lý.
- Invite thêm bạn bè/bạn trong ngành để playtest và ghi lại feedback của mỗi người.
