# Phạm vi kiểm tra LIBERO 1.5.0

## Các điểm đã xử lý

- API kiểm tra trạng thái tài khoản và phiên bản quyền khi xác thực phiên. Admin được tìm kiếm và sửa hồ sơ khách hàng. Thu ngân chỉ tra thành viên đang hoạt động bằng số điện thoại đầy đủ. Khi lưu, API kiểm tra lại liên kết thành viên và từ chối ghi đè hồ sơ đã thay đổi.
- PostgreSQL tuần tự hóa yêu cầu bán hàng có cùng mã giao dịch trước khi tìm giao dịch cũ. Khi gửi lại sau lỗi kết nối, quầy cần giữ nguyên mã. Không dùng chung mã cho hai đơn khác nhau.
- Báo cáo đọc dữ liệu trong cùng một giao dịch Repeatable Read. Doanh thu theo ngày giao hàng trừ khoản hoàn có thể thay đổi khi có hoàn tiền sau kỳ báo cáo. Công nợ và cảnh báo phản ánh thời điểm truy vấn. Ca bán được chọn theo ngày mở ca. Lợi nhuận khi thiếu giá vốn được để trống.
- Đối soát phát hiện chênh lệch để quản lý kiểm tra chứng từ trước khi điều chỉnh. Sách chưa có nhật ký số dư không có mốc đối chiếu tồn kho.

## Bằng chứng kiểm thử trên máy phát triển

- Build Debug và Release trên .NET 10. Chạy kiểm thử xác thực, OTP, khách hàng, mua hàng và WPF. Kết xuất 50 ảnh giao diện sáng và tối, kiểm tra mẫu màn hình tại quầy và quản lý khách hàng. Kiểm tra báo cáo Excel 5 trang tính và PDF 5 trang.
- Chạy `./shopping-tests.ps1 -RetailTest` trên PostgreSQL thử nghiệm. Sáu quầy cùng mua hai cuốn cuối, có cả yêu cầu trùng mã. Phục hồi sang cơ sở dữ liệu riêng và xác nhận 9 ca, 320.000 đồng bán tiền mặt, 100.000 đồng trả nhà cung cấp, tồn cuối bằng 0 và số điện thoại thành viên. Tạo sai lệch có chủ đích để kiểm tra cảnh báo kho và doanh số ca.
- Chạy `./release-tests.ps1` với Docker để kiểm tra khởi tạo, sao lưu, phục hồi và giám sát khi API dừng rồi hoạt động lại.
- `dotnet package list --project Libero.slnx --vulnerable --include-transitive --no-restore` không báo gói có lỗ hổng đã biết trong 4 dự án theo nguồn hiện có. Kết quả chỉ phản ánh thời điểm chạy và phạm vi phụ thuộc đã khôi phục.

## Trước khi vận hành thực tế

- Phiên và OTP lưu trong bộ nhớ tiến trình. Dùng một phiên bản API cho đến khi có kho phiên dùng chung. Hạn chế quyền đọc bản xuất và bản sao lưu chứa thông tin khách hàng. Quy định thời hạn lưu, thử phục hồi định kỳ ngoài máy chủ.
- Kiểm tra ký số, cài mới và nâng cấp trên Windows sạch, máy quét và máy in thật. Xác nhận HTTPS, thư điện tử và thanh toán với cấu hình thực trước khi mở dịch vụ công khai.
- Khi dữ liệu tăng, đo thời gian đối soát toàn bộ lịch sử và bộ nhớ khi xuất báo cáo. Ưu tiên tự động hóa kiểm thử trên CI và tách dần xử lý sự kiện trong RetailWindow sang ViewModel để kiểm thử độc lập.
