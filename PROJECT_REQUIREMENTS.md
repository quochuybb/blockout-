# Yêu Cầu Dự Án · Builder (Block Out!)

## 1. Thông tin chung
- **Đề bài:** Dựng lại cơ chế chính của một game puzzle thành công với **5 màn chơi có độ khó tăng dần**.
- **Game đã chọn:** **Block Out! – Color Sort Puzzle** (Xếp khối theo màu — studio Grand Games).
- **Engine / Platform dự kiến:** Unity (xuất file `.apk` chạy trên Android / Emulator).
- **Thời gian thực hiện:** 72 giờ.
- **Hạn nộp:** **17:00 · 18/12/2026** (nộp qua link TA gửi trong email đề bài).
- **Quy tắc đặt tên bài nộp:** `Mã_Builder_HọTên` (ví dụ: `LA-999999_Builder_NguyenVanA`).
- **Hình thức:** Bài cá nhân (không làm chung).
- **Phỏng vấn:** **22–24/12/2026**.

---

## 2. Yêu cầu sản phẩm & Kỹ thuật

### A. Cơ chế chính (Core Gameplay)
- Đúng luật của **Block Out! – Color Sort Puzzle**.
- Có đủ trạng thái **Thắng**, **Thua**, và **nút Chơi lại (Restart)**.
- Không cần đồ họa cầu kỳ (khối màu đơn giản là đủ), nhưng **cảm giác điều khiển (chạm / kéo) phải mượt**, phản hồi rõ ràng.
- Tuyệt đối **không sao chép code hay tài nguyên** của game gốc (chỉ dựng lại cơ chế).

### B. Hệ thống 5 màn chơi
- **5 màn có độ khó tăng dần:**
  - Màn 1: Người mới chơi hiểu luật ngay.
  - Các màn giữa: Mỗi màn thêm đúng một yếu tố/thử thách mới để người chơi học.
  - Màn 5: Phải suy nghĩ thật sự, khó nhưng công bằng (giải được).
- *Lưu ý:* Nếu không kịp đủ 5 màn thì vẫn nộp — **3 màn chơi mượt tốt hơn 5 màn nhiều lỗi**.

### C. Kiến trúc dữ liệu tách khỏi code (Data-Driven)
- Dữ liệu mỗi màn phải tách riêng khỏi logic code (ví dụ: `JSON`, `ScriptableObject`, CSV/bảng dữ liệu...).
- **Tiêu chuẩn kiểm tra:** Thêm màn thứ 6 chỉ cần thêm file/bản ghi dữ liệu, **không phải sửa code**.

### D. Điểm cộng (Bonus)
- Xây dựng **công cụ tự kiểm tra màn (Level Validator / Solver)**: kiểm tra một màn có giải được không, hoặc tìm số bước tối thiểu để giải.

---

## 3. Danh sách hạng mục cần nộp

| Hạng mục | Yêu cầu chi tiết |
|---|---|
| **1. Bản chơi được** | File `.apk` (hoặc link chơi web trên itch.io, GitHub Pages...) để người chấm chơi được trực tiếp. |
| **2. Mã nguồn** | Link repository công khai (GitHub / GitLab). |
| **3. Nhật ký dùng AI** | File [AI_Log.md](AI_Log.md) theo mẫu (`Việc \| Công cụ \| AI làm gì \| Bạn phải sửa gì`), khoảng **5–15 dòng**. |
| **4. README một trang** | File `README.md` trả lời đủ **4 câu hỏi bắt buộc** (và ghi nguồn nếu có dùng asset miễn phí). |
| **5. Video 1 phút** *(không bắt buộc)* | Quay màn hình chơi qua cả 5 màn. |

### 4 câu hỏi bắt buộc trong `README.md`
1. Bạn chọn game nào, và vì sao?
2. Bạn làm được gì, chưa làm được gì?
3. Màn 5 khó hơn màn 1 ở chỗ nào? Bạn tăng độ khó bằng cách nào?
4. Nếu có thêm 1 tuần, bạn làm gì trước tiên?

---

## 4. Tiêu chí chấm điểm
Hai mentor chấm độc lập theo thang **1–5** (lệch từ 2 điểm trở lên ở một tiêu chí sẽ có người thứ 3 chấm lại). **Đạt khi điểm trung bình >= 3/5.**

| Tiêu chí | Trọng số | Mức điểm 5 |
|---|---|---|
| **Chơi được, cảm giác điều khiển** | **25%** | Đúng luật, không lỗi, chạm/kéo mượt, có phản hồi thắng/thua rõ ràng. |
| **Độ khó tăng hợp lý qua 5 màn** | **25%** | Mỗi màn thêm đúng một điều mới để học; màn 5 khó nhưng công bằng. |
| **Dữ liệu màn tách khỏi code** | **15%** | Thêm màn mới chỉ cần thêm dữ liệu; có công cụ kiểm màn là điểm cộng lớn. |
| **Dùng AI có kiểm soát** | **20%** | Nhật ký cho thấy bạn biết AI làm sai ở đâu và tự kiểm/sửa lại thế nào. |
| **README, tự đánh giá** | **15%** | Thẳng thắn về chỗ còn yếu, kế hoạch tiếp theo cụ thể. |

---

## 5. Chuẩn bị cho buổi phỏng vấn (22–24/12)
- Mở trực tiếp bản chơi và giải thích một quyết định **thiết kế** hoặc **kỹ thuật** (ví dụ: cấu trúc dữ liệu màn, logic kiểm tra hợp lệ/thắng-thua, cách điều phối độ khó).
- Sẵn sàng **sửa nhanh một chi tiết** hoặc **thêm một màn mới ngay tại chỗ** theo yêu cầu của người phỏng vấn (đây là lý do dữ liệu màn cần tách sạch khỏi code).
- Nếu dùng asset miễn phí bên ngoài, phải **ghi nguồn đầy đủ trong `README.md`**.

---

## 6. Checklist thực thi nhanh cho project BlockOut
- [ ] Chơi thử **Block Out! – Color Sort Puzzle** (15–30 phút) để chốt chính xác luật chơi & cảm giác thao tác.
- [ ] Thiết kế cấu trúc dữ liệu màn (`ScriptableObject` hoặc `JSON`) đảm bảo thêm màn không cần đụng code.
- [ ] Dựng core gameplay (di chuyển/xếp khối theo màu, kiểm tra nước đi hợp lệ, điều kiện thắng/thua, nút Restart).
- [ ] Hoàn thiện 5 màn với độ khó tăng dần rõ rệt.
- [ ] *(Điểm cộng)* Viết tool/script kiểm tra màn giải được (BFS/DFS solver trong Unity Editor hoặc script).
- [ ] Build file `.apk` và test thực tế trên Android / Resizable AVD.
- [ ] Cập nhật đầy đủ [AI_Log.md](AI_Log.md) (5–15 dòng, nhấn mạnh lỗi của AI & phần tự sửa).
- [ ] Viết `README.md` trả lời 4 câu hỏi + quay video demo 1 phút (nếu kịp).
- [ ] Đẩy code lên repo công khai và nộp bài trước **17:00 · 18/12/2026**.
