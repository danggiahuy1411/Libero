# Libero

Libero là ứng dụng bán sách trên Windows. Khách hàng có thể tra cứu sách, chuẩn bị giỏ hàng, đặt mua và theo dõi đơn. Nhà sách dùng chung dữ liệu tồn kho với kênh bán hàng. Mỗi lần đặt hoặc hủy đơn đều có lịch sử thay đổi số lượng sách.

## Kiến trúc và công nghệ

| Thành phần | Công nghệ | Trách nhiệm |
| --- | --- | --- |
| Libero | WPF, .NET 10, MVVM, CommunityToolkit.Mvvm, Material Design | Hiển thị danh mục, giỏ hàng, đơn mua, kho sách và các màn hình quản trị theo vai trò |
| Libero.API | ASP.NET Core 10, Entity Framework Core, Npgsql | Xác thực, kiểm tra quyền, xử lý đơn hàng và cập nhật tồn kho |
| Libero.Shared | C# và .NET 10 | Định nghĩa dữ liệu và quy tắc kiểm tra thông tin dùng chung |
| Báo cáo | ClosedXML, PDFsharp WPF | Xuất bảng tính Excel và tài liệu PDF từ cùng một bộ số liệu |
| Cơ sở dữ liệu | PostgreSQL 16, Docker Compose | Lưu tài khoản, sách, giỏ hàng, đơn mua và nhật ký kho |

Ứng dụng WPF gửi yêu cầu HTTP đến API. API là thành phần duy nhất truy cập PostgreSQL. Giỏ hàng lưu theo tài khoản nên khách có thể đăng xuất và tiếp tục mua trong lần đăng nhập sau.

## Cách hoạt động

### Tài khoản và quyền truy cập

Khách đăng ký bằng tên đăng nhập, số điện thoại và mật khẩu từ 8 đến 128 ký tự. Có thể đăng nhập bằng tên hoặc số điện thoại. Mỗi tài khoản chỉ được sửa hồ sơ và mật khẩu của mình.

| Vai trò | Phạm vi hiện có |
| --- | --- |
| Khách hàng | Tra cứu sách, quản lý giỏ, đặt và hủy đơn của mình |
| Nhân viên | Theo dõi tổng quan, quản lý sách, nhập xuất và kiểm kê kho, xử lý đơn hàng |
| Quản trị viên | Quản lý tài khoản, phân loại sách, xem tổng quan và xuất báo cáo kinh doanh |

API kiểm tra phiên và vai trò trên từng yêu cầu. Phiên có hiệu lực tối đa hai giờ và kết thúc khi người dùng đăng xuất hoặc API khởi động lại. Đổi mật khẩu làm mất hiệu lực các phiên cũ.

### Điều hướng và thông báo

Thanh bên hiển thị các chức năng của vai trò đang đăng nhập và tự thu gọn khi cửa sổ hẹp. Dùng nút menu để mở rộng lại. Nút mặt trời và mặt trăng đổi giao diện sáng, tối và lưu lựa chọn trên máy.

Biểu tượng chuông hiển thị số thông báo chưa đọc. Ngăn thông báo hiển thị 50 mục gần nhất, làm mới khi mở và định kỳ 45 giây. Chọn từng thông báo để đánh dấu đã đọc, hoặc dùng **Đánh dấu đã đọc tất cả**. Nhấn Esc để đóng ngăn.

- Khách hàng nhận cập nhật khi đặt, hủy hoặc chuyển trạng thái đơn.
- Nhân viên nhận đơn mới, thông tin khách hủy và cảnh báo khi sách giảm xuống ngưỡng sắp hết hoặc hết hàng.
- Quản trị viên nhận cảnh báo kho và thay đổi quyền. Người dùng có quyền truy cập thay đổi cũng nhận thông báo riêng.

### Từ chọn sách đến nhận hàng

1. **Chọn sách.** Trang chủ giới thiệu 10 sách mới nhất. Khách tìm theo tên sách, tác giả, nhà xuất bản, danh mục hoặc thể loại và nhấn bìa sách để xem giá, mô tả và số lượng còn bán. Có thể tìm không dấu, lọc khoảng giá và sách còn hàng, sắp xếp theo tên, giá hoặc ngày thêm. **Tất cả sách** hiển thị 12 đầu sách mỗi trang. Nếu chưa có ảnh bìa, ứng dụng tự hiển thị bìa chữ theo tên sách và tác giả.
2. **Chuẩn bị giỏ hàng.** Thêm lại cùng một sách sẽ tăng số lượng. Khách có thể tăng, giảm, bỏ từng đầu sách hoặc xóa cả giỏ. Sách trong giỏ chưa được giữ chỗ.
3. **Xác nhận giao hàng.** Trong **Giỏ hàng**, khách kiểm tra người nhận, số điện thoại, địa chỉ, ghi chú và tổng tiền. Thông tin chỉnh tại đây chỉ áp dụng cho đơn hiện tại. Khách thanh toán khi nhận hàng (COD). Hệ thống nhân đơn giá với số lượng của từng đầu sách rồi cộng lại để tính tổng tiền. Hệ thống chưa tính phí vận chuyển riêng.
4. **Đặt đơn.** API đối chiếu toàn bộ giỏ với giá và tồn kho hiện hành. Nếu có thay đổi ảnh hưởng đến đơn, khách cần cập nhật giỏ và xác nhận lại. Khi thành công, hệ thống lưu tên và giá sách lúc mua, tạo đơn chờ xác nhận, trừ tồn kho, ghi nhật ký và dọn giỏ trong cùng một giao dịch.
5. **Theo dõi đơn.** Mục **Đơn mua** hiển thị đơn mới nhất trước và hỗ trợ tìm theo mã đơn, tên sách hoặc lọc trạng thái. Mở **Chi tiết đơn hàng** để xem từng cuốn, thành tiền, địa chỉ và trạng thái. Khách chỉ được hủy đơn đang chờ xác nhận. Khi hủy, hệ thống hoàn số lượng từng sách vào kho một lần.

### Vận hành tại nhà sách

Nhân viên đăng nhập và mở **Tổng quan** để xem số đơn cần xác nhận, số đơn chờ giao, số đơn đang giao và tồn kho của các sách đang bán. Sách còn từ 1 đến 5 cuốn được xếp vào nhóm sắp hết. Sách đã hết hàng được thống kê riêng. Chọn **Tải lại** để cập nhật số liệu.

**Kho sách** cho phép tìm theo mã, tên sách, tác giả hoặc danh mục. Khi thêm sách, nhân viên nhập thông tin, chọn danh mục và lưu. Sách mới có số lượng bằng 0. Bỏ chọn **Đang bán** và lưu để ẩn sách khỏi danh mục của khách nhưng vẫn giữ lịch sử. Có thể bật lại khi tiếp tục kinh doanh.

Trong **Nhập, xuất hoặc kiểm kê**, chọn nghiệp vụ, nhập số lượng và lý do rồi kiểm tra số tồn trước và sau khi thay đổi.

| Nghiệp vụ | Số lượng cần nhập | Kết quả |
| --- | --- | --- |
| Nhập kho | Số cuốn nhận thêm | Tăng tồn kho |
| Xuất kho | Số cuốn đưa ra khỏi kho ngoài đơn bán | Giảm tồn kho, không cho phép âm |
| Kiểm kê thực tế | Tổng số cuốn khả dụng đếm được | Điều chỉnh tồn kho về số thực tế |

**Lịch sử kho** ghi nhận thời điểm, đầu sách, số lượng tăng giảm, tồn sau giao dịch, người thực hiện, lý do và mã đơn liên quan. Khi dữ liệu đã thay đổi trong lúc chỉnh sửa, nhân viên cần tải lại trước khi tiếp tục.

### Xử lý đơn hàng

Trong **Đơn hàng**, nhân viên tìm theo mã đơn, người nhận, tài khoản hoặc điện thoại, lọc theo trạng thái và kiểm tra địa chỉ, danh sách sách cùng số tiền cần thu.

| Trạng thái | Thao tác của nhân viên | Trạng thái tiếp theo |
| --- | --- | --- |
| Chờ xác nhận | Kiểm tra thông tin và xác nhận đơn | Đã xác nhận |
| Đã xác nhận | Bàn giao sách cho đơn vị vận chuyển | Đang giao |
| Đang giao | Xác nhận đã giao và thu đủ tiền COD | Hoàn thành |
| Chờ xác nhận hoặc đã xác nhận | Nhập lý do và xác nhận hủy | Đã hủy |

Hệ thống đã trừ kho khi khách đặt hàng. Các bước xác nhận và giao hàng không trừ thêm. Hủy đơn trước khi giao sẽ hoàn kho một lần. Mỗi lần chuyển trạng thái đều lưu thời gian và tài khoản thực hiện. Khách có thể kiểm tra trạng thái mới trong **Đơn mua**.

### Quản trị cửa hàng

Đăng nhập bằng tài khoản quản trị viên để sử dụng bốn màn hình.

- **Tổng quan** hiển thị doanh thu từ đầu tháng, số đơn mới, đơn đã thu tiền, đơn hủy, xu hướng bán hàng, 5 sách bán chạy, tài khoản và hoạt động quản trị gần đây.
- **Người dùng** hỗ trợ tìm kiếm, lọc theo vai trò hoặc trạng thái khóa và tạo tài khoản nhân viên. Chọn người dùng để đổi vai trò hoặc bật, tắt quyền đăng nhập. Thay đổi quyền sẽ vô hiệu hóa các phiên đang mở. Quản trị viên không thể tự khóa hoặc tự đổi vai trò.
- **Phân loại sách** cho phép thêm, đổi tên và xóa danh mục hoặc thể loại chưa được sử dụng. Mỗi sách thuộc một danh mục và có thể gắn nhiều thể loại. Cần giữ lại ít nhất một danh mục.
- **Báo cáo** cho phép chọn khoảng 1–366 ngày hoặc chọn nhanh 7 ngày, 30 ngày, tháng này và năm nay. Nhấn **Áp dụng** sau khi đổi ngày. Chọn **Excel** hoặc **PDF** để lưu số liệu của kỳ đang hiển thị.

### Cách đọc báo cáo

Các kỳ tính theo giờ Việt Nam (UTC+7), bao gồm ngày đầu và ngày cuối. Kỳ so sánh là khoảng liền trước có cùng số ngày.

| Chỉ tiêu | Cách tính |
| --- | --- |
| Doanh thu COD | Tổng giá trị đơn theo thời điểm xác nhận đã giao và thu tiền |
| Đơn mới, hoàn thành và hủy | Mỗi chỉ tiêu dùng thời điểm phát sinh sự kiện tương ứng. Một đơn tạo tháng trước và hoàn thành tháng này chỉ đóng góp vào doanh thu và số đơn hoàn thành tháng này |
| Sách bán chạy | Xếp theo số cuốn trong đơn hoàn thành, sau đó theo doanh thu. Giá lấy từ chi tiết đơn lúc mua |
| Thu COD theo nhân viên | Ghi nhận cho người xác nhận đã thu tiền |
| Tồn kho | Số cuốn đang bán tại lúc tải báo cáo, phân theo danh mục. Giá trị theo giá bán hiện tại chỉ để tham khảo |
| Tài khoản | Số tài khoản hiện tại theo vai trò, bao gồm cả các tài khoản bị khóa |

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

Đăng ký tài khoản mới hoặc dùng `demo.customer`, `demo.staff`, `demo.admin`. Để trải nghiệm trọn quy trình, đặt đơn bằng `demo.customer`, sau đó đăng nhập `demo.staff` để xử lý đơn. Xem mật khẩu demo ban đầu trên máy bằng lệnh

```powershell
(ConvertFrom-StringData (Get-Content .env -Raw)).DemoPassword
```

### 3. Dừng ứng dụng

Đóng WPF, nhấn Ctrl+C ở cửa sổ API rồi chạy `docker compose stop`. Docker giữ dữ liệu trong volume của dự án `libero-it008`. Giữ lại file `.env` để kết nối trong lần chạy sau và không chia sẻ file này.
