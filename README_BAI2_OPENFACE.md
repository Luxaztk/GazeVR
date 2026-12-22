# Bài tập 2 - OpenFace gaze interaction trong Unity

Demo tách thành hai tiến trình để Unity không phải nạp PyTorch:

```text
Webcam -> OpenFace 3.0 -> yaw/pitch -> UDP JSON :5052 -> Unity -> dwell 1.5 s -> hiệu ứng
```

Scene Unity: `Assets/Scenes/Exercise02_GazeInteraction.unity`

## 1. Chạy nhanh bằng dữ liệu mô phỏng

Mở scene Bài 2 và nhấn Play. Khi chưa có gói UDP hợp lệ, Unity tự chuyển sang chế độ mô phỏng:

- Giữ phím mũi tên phải trong 1,5 giây để kích hoạt thông báo ở góc phải.
- Phím `Space` đặt hướng hiện tại làm tâm nhìn.
- Phím `I` đảo dấu yaw nếu camera/model cho chiều trái-phải ngược với giao diện.
- Phím `R` xóa hiệu chỉnh và trạng thái.

Cũng có thể kiểm tra đúng luồng UDP mà chưa cần model:

```powershell
py OpenFaceBridge/gaze_bridge.py --backend mock --headless
```

## 2. Cài OpenFace 3.0

Khuyến nghị Python 3.10 hoặc 3.11 trên Windows:

```powershell
py -0p
py -3.11 -m venv .venv
.\.venv\Scripts\python.exe -m pip install --upgrade pip
.\.venv\Scripts\python.exe -m pip install -r OpenFaceBridge\requirements.txt
.\.venv\Scripts\python.exe OpenFaceBridge\download_weights.py
```

Nếu `py -0p` không liệt kê Python 3.11, hãy cài Python 3.11 trước. Không tiếp tục bằng Python 3.13 vì `openface-test` hiện phụ thuộc Pillow 9.4.0, gói này không cài được bình thường trên Python 3.13.

Nếu dùng trực tiếp mã nguồn CMU thay vì package, làm theo phần Installation của repository và giữ các weight tương ứng. Bridge hiện dùng API được tài liệu OpenFace 3.0 công bố: `FaceDetector.get_face(...)` và `MultitaskPredictor.predict(...)`.

## 3. Chạy webcam và gửi kết quả sang Unity

Khi hai weight nằm trong `OpenFaceBridge/weights`, chạy:

```powershell
.\.venv\Scripts\python.exe OpenFaceBridge\gaze_bridge.py --backend openface --device cpu
```

Bridge mặc định tìm `Alignment_RetinaFace.pth` và `MTL_backbone.pth` trong thư mục trên. Có thể dùng `--face-model` và `--multitask-model` nếu lưu weight ở chỗ khác. Thư mục weight không nằm trong ZIP code để giữ gói nộp nhỏ.

Bridge đồng thời ghi khung hình đã chú thích vào `OpenFaceBridge/runtime/latest_frame.jpg`. Unity tự đọc ảnh này để hiển thị camera, khung mặt và mũi tên hướng nhìn ngay trong dashboard. Tệp được thay thế liên tục và chỉ nằm trên máy cục bộ.

Sau đó mở scene Bài 2 và nhấn Play. Badge phía trên bên phải chuyển từ `WAITING FOR OPENFACE | KEYBOARD FALLBACK` sang `OPENFACE UDP :5052` khi Unity nhận được khuôn mặt hợp lệ.

Nếu bridge đã chạy trước khi cập nhật code, dừng bằng `Ctrl+C` rồi chạy lại để bắt đầu tạo khung hình preview.

## 4. Đặc trưng và luật tương tác

OpenFace trả về hai giá trị liên tục:

- `yaw`: góc nhìn theo phương ngang, dùng để phân loại trái/phải.
- `pitch`: góc nhìn theo phương dọc, dùng để phân loại trên/dưới và trực quan hóa.

Unity xử lý theo thứ tự:

1. Trừ tâm nhìn đã hiệu chỉnh.
2. Lọc mượt theo thời gian để giảm rung.
3. So sánh yaw với ngưỡng `0.15 rad` (khoảng 8,6 độ).
4. Tích lũy thời gian nhìn liên tục; nhìn lệch khỏi vùng sẽ đặt tiến độ về 0.
5. Kích hoạt hiệu ứng khi tiến độ đạt `1.5 s`.

Các ngưỡng nằm trong component `GazeDemoController`, có thể chỉnh trực tiếp trong Inspector theo camera, khoảng cách ngồi và người dùng.

## 5. Gói dữ liệu UDP

```json
{"yaw":0.21,"pitch":-0.04,"confidence":0.93,"faceDetected":true,"timestamp":1790000000.0}
```

UDP chỉ chạy trên `127.0.0.1`. Ảnh webcam không ra khỏi máy; bridge chỉ duy trì một JPEG preview cục bộ và ghi đè nó liên tục để Unity hiển thị.

## 6. Kiểm thử

- EditMode tests kiểm tra giữ đủ thời gian và reset khi nhìn ra ngoài vùng.
- PlayMode test kiểm tra scene tạo đủ camera panel, gaze analytics, gaze plot và hiệu ứng kích hoạt.
- Chế độ mock kiểm tra được Python, UDP, bộ nhận Unity và hiệu ứng mà không phụ thuộc webcam/model.
- UAT với người thật vẫn cần thực hiện vì dấu yaw, ánh sáng, kính mắt và góc camera có thể làm thay đổi kết quả.

## Nguồn

- OpenFace 3.0: https://github.com/CMU-MultiComp-Lab/OpenFace-3.0
- Bài báo OpenFace 3.0: https://arxiv.org/abs/2506.02891
