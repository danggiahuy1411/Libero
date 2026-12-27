# Phát hành LIBERO 1.5.0

## Kiểm tra bản dựng

Mỗi lần push hoặc mở pull request vào `huong`, xem hai công việc trong GitHub Actions → Libero delivery.

- Windows biên dịch bằng .NET 10, kiểm tra WPF, đóng gói ZIP và MSI, giải nén và so SHA256. Máy tạm cài mới 1.5.0, gỡ, cài 1.4.0 dựng từ commit b2cb784, nâng lên 1.5.0, thử hạ phiên bản rồi gỡ. Kiểm tra phiên bản chương trình, đăng ký ứng dụng và lối tắt. Khi lỗi, tải installer-diagnostics trong 3 ngày.
- Linux khởi động các cụm Docker riêng để kiểm tra khởi tạo, xoay vòng sao lưu, khôi phục PostgreSQL, HTTPS, WebDAV mã hóa, cảnh báo và phục hồi. Không sử dụng thông tin production.
- Chỉ chọn bản của đúng SHA khi cả hai công việc thành công. Gói Windows của lần push được lưu 14 ngày. Đây là bản chưa ký. Trên máy ký tin cậy, đặt tệp vào `out`, chạy `./sign-msi.ps1 -Thumbprint $thumbprint -TimestampUrl $timestampUrl`, sau đó chạy `./installer-tests.ps1 -Variant signed`. Không phát hành bản TEST. Thử cài bản đã ký trên máy cửa hàng, kiểm tra máy quét, in phiếu và API qua HTTPS.

## Chuẩn bị máy chủ một lần

1. Tạo tài khoản Linux chuyên dụng `libero`, có Git, flock, Docker Compose v2 và quyền điều khiển Docker. Bảo vệ như tài khoản quản trị. Clone nhánh huong vào `/srv/libero` với quyền chỉ đọc GitHub. Dùng khóa riêng khác cho kết nối từ Actions. Xác minh host key hai chiều qua kênh độc lập.
2. Khởi tạo theo phần triển khai công khai trong README. Kiểm tra DNS, HTTPS, email, kho mã hóa và phục hồi độc lập. Đổi mật khẩu quản trị và bỏ mật khẩu khởi tạo trước khi tự động hóa. Lưu cấu hình ngoài Git.
3. Quản trị viên cài bản đã rà soát bằng `sudo install -o root -g root -m 755 ops/receive.sh /usr/local/bin/libero-receive`. Trong authorized_keys của libero, giới hạn khóa nhận triển khai bằng tiền tố `restrict,command="/usr/local/bin/libero-receive"` trước khóa công khai. Cập nhật bản đã cài riêng khi thay đổi script.
4. Bảo vệ nhánh huong, yêu cầu duyệt thay đổi workflow và script triển khai. Tạo GitHub environment `production` chỉ cho huong, yêu cầu người duyệt. Thêm secrets DEPLOY_HOST (tên DNS), DEPLOY_KEY (khóa SSH riêng dành cho Actions) và DEPLOY_KNOWN_HOSTS (dòng known_hosts đã xác minh). Không đưa mật khẩu cơ sở dữ liệu lên runner.
5. Khi đã sẵn sàng, đặt biến cấp repository `LIBERO_DEPLOY` thành `enabled`. GitHub cần có workflow trên nhánh mặc định để nhận workflow_dispatch. Chọn Run workflow trên huong và duyệt sau khi hai nhóm test đạt. Push thông thường không triển khai. Xóa biến để tắt.

## Xử lý sự cố

Máy chủ chỉ nhận SHA hiện tại của huong, yêu cầu checkout sạch và sao lưu thành công trước khi đổi mã. Docker dựng lại API tại máy chủ. Kiểm tra HTTPS sau khi dựng. Phiên trong bộ nhớ có thể mất khi API khởi động lại.

Nếu triển khai bị ngắt, ngừng tiếp nhận đơn, kiểm tra nhật ký Compose và đối chiếu HEAD với `.git/active-release` và `.git/previous-release`. Chỉ quay về SHA cũ và chạy lại `sh ops/deploy.sh` sau khi xác minh tương thích schema. Nếu cần phục hồi, dùng database mới và đối soát giao dịch phát sinh sau lần sao lưu. Không tự động ghi đè dữ liệu. Sau khi dịch vụ ổn định, kiểm tra đăng nhập, đặt đơn thử và trạng thái đồng bộ ngoài máy.
