# Libero

Ứng dụng bán sách WPF, ASP.NET Core API và PostgreSQL 16. Cần Windows, .NET SDK 10, PowerShell 7 và Docker Desktop chạy Linux containers.

## Chạy trên máy phát triển

Mở PowerShell tại thư mục chứa Libero.slnx. Khởi động Docker Desktop rồi chạy

```powershell
dotnet build Libero.slnx
./dev.ps1
```

Chờ API báo đang lắng nghe tại http://localhost:5000. Giữ cửa sổ này mở. Chạy WPF trong cửa sổ PowerShell thứ hai tại cùng thư mục.

```powershell
dotnet run --project Libero.csproj
```

Lần đầu, dev.ps1 tạo file .env với mật khẩu ngẫu nhiên, khởi động PostgreSQL trên 127.0.0.1:55432 và áp dụng migration. Docker Compose dùng project libero-it008 và volume riêng. Giữ file .env cùng dữ liệu local, tránh chia sẻ hoặc commit file này. Tạo lại file không đổi mật khẩu trong volume hiện có.

Ba tài khoản demo là demo.customer, demo.staff và demo.admin. Xem mật khẩu chung trên máy cá nhân bằng

```powershell
(ConvertFrom-StringData (Get-Content .env -Raw)).DemoPassword
```

Chỉ bật SeedDemo trong Development. API thêm tài khoản chưa có, giữ nguyên mật khẩu đã đổi và chỉ nạp 24 sách khi bảng Books trống. Dữ liệu sách lấy từ 24 mục đầu của 0002_extra_books.sql trong bản LIBERO tham khảo, dùng số bản sao làm số lượng tồn.

## Kiểm tra và dừng

Trong lúc API đang chạy, mở PowerShell 7 ở thư mục dự án và chạy `./smoke.ps1`. Script kiểm tra API local, dùng ba tài khoản demo và tạo một tài khoản Customer ngẫu nhiên rồi xóa tài khoản này trong database Compose. Cần giữ mật khẩu demo ban đầu để chạy script.

Đóng WPF và nhấn Ctrl+C ở cửa sổ API trước khi build lại cùng cấu hình. Chạy `docker compose stop` để dừng PostgreSQL và giữ dữ liệu.

## Quyền truy cập

- POST /api/auth/register và /api/auth/login cho phép truy cập ẩn danh, giới hạn chung 30 yêu cầu mỗi phút theo IP. Đăng ký luôn tạo Customer.
- Gửi Authorization: Bearer <accessToken> cho những yêu cầu tiếp theo. Token lưu trong bộ nhớ API, hết hạn sau 2 giờ hoặc khi API khởi động lại.
- Cả ba vai trò được đọc GET /api/books và thay đổi hồ sơ hoặc mật khẩu của chính mình qua PUT /api/auth/{userId}/profile và PUT /api/auth/{userId}/password.
- GET /api/books/inventory dành cho Staff và Admin. GET /api/users chỉ dành cho Admin.
- POST /api/auth/logout thu hồi phiên hiện tại. Đổi mật khẩu vô hiệu hóa các phiên cũ. API kiểm tra trạng thái hoạt động và vai trò hiện hành trên mỗi yêu cầu.

HTTP loopback và token lưu trong bộ nhớ phù hợp cho môi trường phát triển một API. Khi triển khai cần cấu hình HTTPS, chuỗi kết nối riêng, tắt dữ liệu demo và dùng kho phiên dùng chung nếu chạy nhiều instance.
