# Libero

Libero là ứng dụng bán sách trên Windows. Khách hàng có thể tra cứu sách, chuẩn bị giỏ hàng, đặt mua và theo dõi đơn. Nhà sách dùng chung dữ liệu tồn kho với kênh bán hàng. Mỗi lần đặt hoặc hủy đơn đều có lịch sử thay đổi số lượng sách.

## Kiến trúc và công nghệ

| Thành phần | Công nghệ | Trách nhiệm |
| --- | --- | --- |
| Libero | WPF, .NET 10, MVVM, CommunityToolkit.Mvvm, Material Design | Hiển thị danh mục, giỏ hàng, đơn mua và hồ sơ theo vai trò |
| Libero.API | ASP.NET Core 10, Entity Framework Core, Npgsql | Xác thực, kiểm tra quyền, xử lý đơn hàng và cập nhật tồn kho |
| Libero.Shared | C# và .NET 10 | Định nghĩa dữ liệu và quy tắc kiểm tra thông tin dùng chung |
| Cơ sở dữ liệu | PostgreSQL 16, Docker Compose | Lưu tài khoản, sách, giỏ hàng, đơn mua và nhật ký kho |

Ứng dụng WPF gửi yêu cầu HTTP đến API. API là thành phần duy nhất truy cập PostgreSQL. Giỏ hàng lưu theo tài khoản nên khách có thể đăng xuất và tiếp tục mua trong lần đăng nhập sau.

## Cách hoạt động

### Tài khoản và quyền truy cập

Khách đăng ký bằng tên đăng nhập, số điện thoại và mật khẩu từ 8 đến 128 ký tự. Có thể đăng nhập bằng tên hoặc số điện thoại. Mỗi tài khoản chỉ được sửa hồ sơ và mật khẩu của mình.

| Vai trò | Phạm vi hiện có |
| --- | --- |
| Khách hàng | Tra cứu sách, quản lý giỏ, đặt và hủy đơn của mình |
| Nhân viên | Tra cứu sách và xem dữ liệu kho qua API |
| Quản trị viên | Tra cứu sách, xem kho và danh sách người dùng qua API |

API kiểm tra phiên và vai trò trên từng yêu cầu. Phiên có hiệu lực tối đa hai giờ và kết thúc khi người dùng đăng xuất hoặc API khởi động lại. Đổi mật khẩu làm mất hiệu lực các phiên cũ.

### Từ chọn sách đến nhận hàng

1. **Chọn sách.** Trang chủ giới thiệu 10 sách mới nhất. Khách tìm theo tên sách, tác giả hoặc nhà xuất bản và mở **Xem chi tiết** để kiểm tra giá, mô tả và số lượng còn bán.
2. **Chuẩn bị giỏ hàng.** Thêm lại cùng một sách sẽ tăng số lượng. Khách có thể tăng, giảm, bỏ từng đầu sách hoặc xóa cả giỏ. Sách trong giỏ chưa được giữ chỗ.
3. **Xác nhận giao hàng.** Trong **Giỏ hàng**, khách kiểm tra người nhận, số điện thoại, địa chỉ, ghi chú và tổng tiền. Thông tin chỉnh tại đây chỉ áp dụng cho đơn hiện tại. Khách thanh toán khi nhận hàng (COD). Hệ thống nhân đơn giá với số lượng của từng đầu sách rồi cộng lại để tính tổng tiền. Hệ thống chưa tính phí vận chuyển riêng.
4. **Đặt đơn.** API đối chiếu toàn bộ giỏ với giá và tồn kho hiện hành. Nếu có thay đổi ảnh hưởng đến đơn, khách cần cập nhật giỏ và xác nhận lại. Khi thành công, hệ thống lưu tên và giá sách lúc mua, tạo đơn chờ xác nhận, trừ tồn kho, ghi nhật ký và dọn giỏ trong cùng một giao dịch.
5. **Theo dõi đơn.** Mục **Đơn mua** hiển thị đơn mới nhất trước. Mở **Chi tiết đơn hàng** để xem từng cuốn, thành tiền, địa chỉ và trạng thái. Khách chỉ được hủy đơn đang chờ xác nhận. Khi hủy, hệ thống hoàn số lượng từng sách vào kho một lần.

## Hướng dẫn chạy trên Windows

Cần .NET 10 SDK, PowerShell 7 và Docker Desktop ở chế độ Linux containers. Mở Docker Desktop và dùng PowerShell tại thư mục chứa `Libero.slnx`.

### 1. Khởi động dữ liệu và API

```powershell
dotnet build Libero.slnx
./dev.ps1
```

Lần chạy đầu, script tạo mật khẩu trong `.env`, khởi động PostgreSQL tại `127.0.0.1:55432`, áp dụng migration và nạp 24 sách mẫu nếu danh mục trống. Chờ API lắng nghe tại `http://localhost:5000` và giữ cửa sổ này mở.

### 2. Mở ứng dụng

Trong cửa sổ PowerShell thứ hai tại cùng thư mục, chạy

```powershell
dotnet run --project Libero.csproj
```

Đăng ký tài khoản mới hoặc dùng `demo.customer`, `demo.staff`, `demo.admin`. Để trải nghiệm mua sách, chọn `demo.customer`. Xem mật khẩu demo ban đầu trên máy bằng lệnh

```powershell
(ConvertFrom-StringData (Get-Content .env -Raw)).DemoPassword
```

### 3. Dừng ứng dụng

Đóng WPF, nhấn Ctrl+C ở cửa sổ API rồi chạy `docker compose stop`. Docker giữ dữ liệu trong volume của dự án `libero-it008`. Giữ lại file `.env` để kết nối trong lần chạy sau và không chia sẻ file này.
