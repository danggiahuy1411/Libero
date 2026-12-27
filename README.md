# Libero

Libero là ứng dụng bán sách trên Windows. Khách hàng có thể tra cứu sách, chuẩn bị giỏ hàng, đặt mua và theo dõi đơn. Quầy thu ngân và cửa hàng trực tuyến cùng sử dụng một kho sách. Nhà sách theo dõi ca bán, nhập hàng, công nợ và kết quả kinh doanh. Mỗi lần đặt hoặc hủy đơn đều có lịch sử thay đổi số lượng sách.

## Kiến trúc và công nghệ

| Thành phần | Công nghệ | Trách nhiệm |
| --- | --- | --- |
| Libero | WPF, .NET 10, MVVM, CommunityToolkit.Mvvm, Material Design | Hiển thị danh mục, giỏ hàng, đơn mua, kho sách và các màn hình quản trị theo vai trò |
| Libero.API | ASP.NET Core 10, Entity Framework Core, Npgsql | Xác thực, kiểm tra quyền, xử lý đơn hàng và cập nhật tồn kho |
| Libero.Shared | C# và .NET 10 | Định nghĩa dữ liệu và quy tắc kiểm tra thông tin dùng chung |
| Email | MailKit, SMTP, Mailpit | Gửi mã xác minh, mã đặt lại mật khẩu và thư xác nhận đơn hàng |
| Báo cáo | ClosedXML, PDFsharp WPF | Xuất bảng tính Excel và tài liệu PDF từ cùng một bộ số liệu |
| Cơ sở dữ liệu | PostgreSQL 16, Docker Compose | Lưu tài khoản, sách, giỏ hàng, đơn mua và nhật ký kho |

Ứng dụng WPF gửi yêu cầu HTTP đến API. API là thành phần duy nhất truy cập PostgreSQL. Giỏ hàng lưu theo tài khoản nên khách có thể đăng xuất và tiếp tục mua trong lần đăng nhập sau.

## Cách hoạt động

### Tài khoản và quyền truy cập

Khách đăng ký bằng tên đăng nhập, số điện thoại và mật khẩu từ 8 đến 128 ký tự. Số điện thoại gồm 9–15 chữ số, có thể bắt đầu bằng dấu +. Hồ sơ cho phép để trống CCCD. Có thể đăng nhập bằng tên hoặc số điện thoại. Mỗi tài khoản chỉ được sửa hồ sơ và mật khẩu của mình.

Lưu email trong hồ sơ rồi chọn xác minh. Mã gồm 6 chữ số, có hiệu lực 5 phút và tối đa 5 lần thử. Sau 60 giây có thể yêu cầu gửi lại. Mã được lưu tạm trên máy chủ và hết hiệu lực khi API khởi động lại. Nếu quên mật khẩu, dùng email đã xác minh để nhận mã đặt lại từ màn hình đăng nhập. Khi đổi địa chỉ email, cần xác minh lại.

| Vai trò | Phạm vi hiện có |
| --- | --- |
| Khách hàng | Tra cứu, lưu và đánh giá sách, quản lý giỏ và địa chỉ, đặt hàng, hủy đơn và mua lại |
| Nhân viên | Theo dõi tổng quan và làm việc theo quyền được cấp về danh mục, kho, mua hàng, đơn hàng, thu ngân và Excel |
| Quản trị viên | Phân quyền, quản lý danh mục, kiểm soát ca bán, công nợ, thu chi, lãi ròng và báo cáo kinh doanh |

API kiểm tra phiên và vai trò trên từng yêu cầu. Phiên có hiệu lực tối đa hai giờ và kết thúc khi người dùng đăng xuất hoặc API khởi động lại. Đổi mật khẩu làm mất hiệu lực các phiên cũ.

### Trải nghiệm mua sách

- Chọn **Bán chạy** để xếp sách theo số bản đã giao thành công. Dùng **Yêu thích** để xem các sách đã lưu. Chi tiết sách hiển thị sách liên quan và tối đa 50 đánh giá mới nhất. Sau khi đơn hoàn thành, mỗi khách có thể chấm từ 1 đến 5 sao kèm nhận xét một lần cho mỗi đầu sách.
- Trong giỏ hàng, khách có thể lưu nhiều địa chỉ, chọn địa chỉ mặc định hoặc nhập thông tin cho riêng lần giao này. Sau khi đặt đơn, hệ thống xếp thư xác nhận vào hàng đợi nếu email đã xác minh.
- **Mua lại** thêm sách từ đơn cũ vào giỏ để khách kiểm tra giá hiện tại trước khi đặt. Nếu có sách ngừng bán hoặc không đủ hàng, giỏ được giữ nguyên.

### Ưu đãi, thanh toán và hậu mãi

Mở **Dịch vụ** trên thanh công cụ để xem điểm, danh sách ưu đãi và trạng thái từng yêu cầu. Admin tạo hoặc cập nhật mã gồm 3–20 chữ in hoa và số, mức giảm 1–90%, giá trị tiền sách tối thiểu và ngày cuối theo giờ Việt Nam. Chọn phạm vi toàn cửa hàng, một mã sách hoặc một mã danh mục. Mức tối thiểu và tỷ lệ giảm chỉ tính trên các sách thuộc phạm vi. Mỗi tài khoản dùng một lần cho mỗi mã, đơn hủy được dùng lại. Tiền giảm làm tròn xuống đến đồng.

| Hạng | Điểm tích lũy | Phí giao nhanh |
| --- | --- | --- |
| Thành viên | 0–99 | 30.000 đ |
| Bạc | 100–499 | 15.000 đ |
| Vàng | Từ 500 | Miễn phí |

Mỗi 10.000 đ trên tổng tiền sách sau giảm của các đơn đã giao được 1 điểm, loại đơn đã hoàn tiền. Điểm dùng để xếp hạng. Giao tiêu chuẩn miễn phí. Giao nhanh miễn phí từ 500.000 đ tiền sách trước ưu đãi.

- **VNPAY** mở trang thanh toán trong trình duyệt. Có thể mở lại từ **Dịch vụ** trong 15 phút. Nhà sách chờ thông báo có chữ ký từ cổng trước khi xác nhận. Đơn chưa thu quá hạn được hủy tự động và hoàn kho. Nếu tiền đến sau hủy, Admin cần đối soát và hoàn lại.
- **Đổi trả** trong 7 ngày kể từ khi giao thành công. Khách nhập lý do, chọn số cuốn trên từng dòng và để 0 cho sách giữ lại. Mỗi đơn gửi một yêu cầu. Nhân viên kiểm tra sách, chọn tình trạng chung cho lô nhận hoặc từ chối kèm lý do. Chỉ sách tốt được nhập lại kho bán. Khi đổi, hệ thống xuất đúng số lượng từng đầu sách đã chọn.
- **Hoàn tiền** theo tiền sách sau ưu đãi, tính theo tỷ lệ số cuốn trả từng dòng và làm tròn xuống đến đồng. Trả cả đơn được hoàn cả phí giao. Admin chuyển tiền qua kênh bên ngoài, nhập mã chứng từ rồi chọn **Đã hoàn tiền** để ghi sổ. Báo cáo, số bán và điểm phản ánh khoản hoàn sau khi ghi sổ.
- **Phiếu bán hàng** có trong **Dịch vụ → Chi tiết sách · PDF · In** sau khi giao thành công. Khách chỉ xem được đơn của mình. Nhân viên có thể tra theo mã đơn. Phiếu thể hiện từng đầu sách, giảm giá, phí giao và số tiền thực thu sau hoàn. Đây là chứng từ nội bộ, không thay thế hóa đơn thuế.
- **Đánh giá** cho phép Admin ẩn hoặc hiện lại nhận xét. Nội dung bị ẩn được loại khỏi danh sách công khai và điểm trung bình.

### Bán tại quầy và quản lý ca

Admin mở **Tại quầy → Phân quyền**, chọn nhân viên, đánh dấu chức năng và lưu. Nhân viên mặc định có quyền sửa danh mục, điều chỉnh kho, xử lý đơn và nhập hàng từ nhà cung cấp. Quyền thu ngân và quyền nhập xuất Excel có giá vốn được cấp riêng. API kiểm tra quyền khi thực hiện thao tác. Chọn **Tải lại** để cập nhật các tab sau khi đổi quyền.

1. Tại **Ca bán**, nhập tiền có sẵn trong két và mở ca. Mỗi thu ngân chỉ có một ca mở tại một thời điểm.
2. Trong **Bán hàng**, đặt con trỏ vào ô tìm sách. Dùng máy quét ở chế độ bàn phím gửi ISBN và Enter. Mỗi lần quét thêm một cuốn. Có thể tìm theo mã nội bộ hoặc tên sách và nhập số lượng thủ công.
3. Để trống số điện thoại khi bán cho khách lẻ hoặc nhập số điện thoại của tài khoản khách hàng đang hoạt động để liên kết đơn và tích điểm. Nhập tiền khách đưa, kiểm tra tiền thừa và chọn **Thu tiền mặt**. Quầy bán theo giá niêm yết, không tính phí giao. Hệ thống kiểm tra giá và tồn trước khi ghi đơn đã hoàn thành, trừ kho và cộng doanh số ca.
4. Chọn **Xem và in phiếu** để lưu PDF hoặc in. Muốn in lại, vào **Ca bán**, chọn ca, mở **Đơn của ca** rồi chọn giao dịch. Khi mất kết nối trong lúc thu tiền, kiểm tra danh sách giao dịch trước khi tạo đơn mới.
5. Đếm két và chốt ca. Tiền phải có bằng tiền đầu ca cộng số tiền bán thực thu tại quầy. Chênh lệch phải có giải trình. Admin có thể chốt thay. Cần đóng ca trước khi thu hồi quyền thu ngân hoặc khóa tài khoản.

| Phím tại quầy | Thao tác |
| --- | --- |
| F2 | Đưa con trỏ về ô tìm hoặc quét ISBN |
| F4, Enter | Nhập số lượng rồi thêm sách đã chọn |
| +, −, Delete | Tăng, giảm hoặc bỏ dòng đang chọn trong giỏ |
| F6 | Nhập số tiền khách đưa |
| F9 | Mở bước xác nhận thu tiền. Kiểm tra tên thành viên và tiền thừa trước khi đồng ý |
| F5 | Tải lại dữ liệu quầy |

### Quản lý khách hàng

Admin vào **Tại quầy → Khách hàng**, tìm theo mã tài khoản, tên đăng nhập, họ tên không dấu, điện thoại hoặc email. Chọn một khách để xem điểm, hạng thành viên, tiền đã thu sau hoàn và lịch sử giao dịch trực tuyến lẫn tại quầy. Chọn đơn đã giao để mở phiếu bán hàng. Danh sách khách và lịch sử tải thêm 50 dòng mỗi lần.

Admin có thể sửa họ tên, điện thoại và khóa hoặc mở tài khoản. Nếu hồ sơ đã thay đổi, tải lại trước khi lưu. Đổi liên hệ không sửa tên và số điện thoại đã chốt trên đơn cũ. Thu ngân chỉ cần số điện thoại chính xác để đối chiếu tên trước khi thu. Các giao dịch khách lẻ không gắn với hồ sơ thành viên.

### ISBN, bảng tính và dự trữ sách

**Tại quầy → Danh mục** cho phép gán ISBN-10 hoặc ISBN-13 hợp lệ cho sách có sẵn. Hệ thống quy đổi về ISBN-13 và kiểm tra trùng. Một ISBN có thể dùng cho nhiều cuốn cùng đầu sách.

Chọn **Tải mẫu** để lấy bảng Excel gồm ISBN, tên sách, tác giả, mã danh mục, giá bán, tồn kho và giá vốn. Giữ ISBN ở dạng văn bản. Nhập từ 1 đến 1.000 đầu sách mới mỗi lần, không dùng công thức. Giá bán là số nguyên đồng dương. Nếu có tồn đầu kỳ, cần khai giá vốn. **Xem trước** hiển thị lỗi theo dòng. API kiểm tra lại khi xác nhận và chỉ ghi khi toàn bộ bảng hợp lệ. Nhập Excel dùng cho tồn đầu kỳ, không tạo khoản phải trả nhà cung cấp. Sách đã có trong kho được nhập thêm qua phiếu nhập. **Xuất Excel** tải danh mục hiện tại kèm tồn và giá vốn.

**Cần nhập** hiển thị tối đa 200 đầu sách ưu tiên. Hệ thống ước lượng nhu cầu 14 ngày từ số cuốn đã bán trong 30 ngày gần nhất sau khi trừ sách trả, cộng dự trữ 5 cuốn rồi trừ tồn hiện tại. Sách còn tối đa 5 cuốn được đề xuất nhập ít nhất một cuốn. Nhà sách quyết định số lượng thực nhập.

### Thu chi, công nợ và lãi ròng

Admin mở **Tại quầy → Thu chi** để ghi thu khác, chi phí, thuế hoặc khoản đã trả nhà cung cấp. Nhập số tiền dương và nội dung chứng từ. Khi trả nhà cung cấp, chọn đúng phiếu nhập. Mỗi phiếu có thể được thanh toán nhiều lần trong phạm vi dư nợ. Hệ thống ghi sổ các giao dịch đã thực hiện bên ngoài, không tự chuyển tiền và không thay đổi két của ca bán.

Khi nâng cấp, tất cả phiếu nhập cũ chưa có dữ liệu thanh toán được coi là còn nợ toàn bộ. Cần đối chiếu và ghi nhận các khoản đã thanh toán trước khi sử dụng số dư.

Tại **Tại quầy → Tài chính**, chọn kỳ tối đa 366 ngày theo giờ Việt Nam. Lãi ròng bằng lãi gộp tiền sách cộng phí giao thu của khách và thu khác, trừ chi phí và thuế đã ghi sổ. Thanh toán nhà cung cấp chỉ giảm dư nợ vì giá vốn đã được ghi nhận theo sách bán. Không nhập lại doanh số bán hàng vào thu khác. Khi còn dòng thiếu vốn, hệ thống chưa hiển thị lãi ròng. Cần nhập đủ các khoản như lương, thuê mặt bằng, phí vận chuyển và thuế để kết quả phản ánh hoạt động thực tế.

Chọn **Xem báo cáo** để chốt số liệu rồi chọn **Excel** hoặc **PDF**. Hai định dạng dùng cùng dữ liệu với màn hình. Báo cáo gồm kết quả kinh doanh, sổ thu chi, công nợ, ca bán và đối soát. Kết quả kinh doanh tính theo ngày giao hàng và các khoản ghi sổ trong kỳ. Danh sách ca tính theo ngày mở ca. Dư nợ và chênh lệch toàn hệ thống tính tại thời điểm lập báo cáo. Để lấy các thay đổi mới, chọn **Xem báo cáo** lần nữa.

Đối soát so sánh tồn kho với số dư gần nhất trong nhật ký, giá trị đơn với chi tiết và phí giao, doanh số ca với các đơn tiền mặt, tiền thực đếm với tiền phải có và khoản thanh toán với giá trị phiếu nhập. Sách chưa có nhật ký số dư chưa được đối chiếu tồn. Chênh lệch két đã giải trình vẫn xuất hiện để Admin theo dõi. Hệ thống chỉ hiển thị cảnh báo, người quản lý cần kiểm tra chứng từ trước khi điều chỉnh.

### Vận hành nhà sách

Nhân viên và Admin mở **Dịch vụ → Vận hành**.

1. Admin mở **Nhà cung cấp**, nhập tên, thông tin liên hệ và bật giao dịch. Tắt giao dịch để ngừng nhập hàng mà vẫn giữ các phiếu cũ.
2. Trong **Nhập kho**, chọn nhà cung cấp và số phiếu, tìm sách bằng mã hoặc tên rồi thêm số lượng và đơn giá. Nếu sách còn tồn và chưa có giá vốn, nhập giá vốn đầu kỳ mỗi cuốn. Kiểm tra từng dòng và tổng tiền trước khi xác nhận. Hệ thống ghi toàn bộ phiếu cùng biến động kho trong một giao dịch. Mỗi nhà cung cấp dùng một số phiếu duy nhất cho mỗi lần nhập.
3. Tra lại **Phiếu nhập** để xem thời điểm, người thực hiện, số lượng, đơn giá và giá vốn trước và sau nhập. Giá vốn bình quân bằng tổng giá trị tồn trước nhập cộng tiền nhập, chia cho số cuốn sau nhập. Điều chỉnh kho thông thường không thay thế phiếu mua hàng.
4. Admin chọn **Lãi gộp** và khoảng ngày giao theo giờ Việt Nam. Hệ thống lưu giá vốn từng dòng khi đặt hàng, trừ giá vốn sách bán khỏi tiền sách sau giảm và hoàn. Sách hỏng không nhập lại kho. Khi đổi sách, hệ thống tính thêm vốn sách xuất thay thế. Các dòng thiếu vốn được báo riêng. Chỉ tiêu này chưa trừ chi phí vận hành, vận chuyển hay thuế.
5. **Nhật ký** chỉ dành cho Admin, ghi các yêu cầu thay đổi dữ liệu của Staff và Admin theo thời điểm, mã người dùng, vai trò, tuyến API, mã đối tượng trên tuyến nếu có và kết quả HTTP. Hệ thống không lưu nội dung yêu cầu hay mật khẩu trong nhật ký này.

Danh mục từ 240 đầu sách được tìm kiếm, lọc và phân trang tại máy chủ. PostgreSQL dùng phần mở rộng `unaccent` để tìm tiếng Việt không dấu. Docker PostgreSQL của dự án có sẵn phần mở rộng này. Nếu dùng PostgreSQL quản lý riêng, cần cho phép tạo `unaccent` hoặc cài sẵn trong database trước lần khởi chạy API.

### Điều hướng và thông báo

Thanh bên hiển thị các chức năng của vai trò đang đăng nhập và tự thu gọn khi cửa sổ hẹp. Dùng nút menu để mở rộng lại. Nút mặt trời và mặt trăng đổi giao diện sáng, tối và lưu lựa chọn trên máy.

Biểu tượng chuông hiển thị số thông báo chưa đọc. Ngăn thông báo tải 50 mục mỗi lần và cho phép xem tiếp lịch sử, làm mới khi mở và định kỳ 45 giây. Chọn từng thông báo để đánh dấu đã đọc, hoặc dùng **Đánh dấu đã đọc tất cả**. Nhấn Esc để đóng ngăn.

- Khách hàng nhận cập nhật khi đặt, hủy hoặc chuyển trạng thái đơn.
- Nhân viên nhận đơn mới, thông tin khách hủy và cảnh báo khi sách giảm xuống ngưỡng sắp hết hoặc hết hàng.
- Quản trị viên nhận cảnh báo kho và thay đổi quyền. Người dùng có quyền truy cập thay đổi cũng nhận thông báo riêng.

### Từ chọn sách đến nhận hàng

1. **Chọn sách.** Trang chủ giới thiệu 10 sách mới nhất. Khách tìm theo tên sách, tác giả, nhà xuất bản, danh mục hoặc thể loại và nhấn bìa sách để xem giá, mô tả và số lượng còn bán. Có thể tìm không dấu, lọc khoảng giá và sách còn hàng, sắp xếp theo tên, giá hoặc ngày thêm. **Tất cả sách** hiển thị 12 đầu sách mỗi trang. Nếu chưa có ảnh bìa, ứng dụng tự hiển thị bìa chữ theo tên sách và tác giả.
2. **Chuẩn bị giỏ hàng.** Thêm lại cùng một sách sẽ tăng số lượng. Khách có thể tăng, giảm, bỏ từng đầu sách hoặc xóa cả giỏ. Sách trong giỏ chưa được giữ chỗ.
3. **Xác nhận giao hàng.** Trong **Giỏ hàng**, khách kiểm tra người nhận, số điện thoại, địa chỉ, ghi chú và tổng tiền. Thông tin chỉnh tại đây chỉ áp dụng cho đơn hiện tại. Khách chọn thanh toán khi nhận hàng (COD) hoặc VNPAY nếu nhà sách đã cấu hình. Giá mới phải là số nguyên đồng. Nếu sách cũ còn giá lẻ, nhân viên cần cập nhật giá trước khi khách đặt. Giá đã chốt trong các đơn cũ được giữ nguyên. API tính tổng tiền sách, trừ ưu đãi rồi cộng phí giao hàng. Khách kiểm tra bảng tính trước khi xác nhận.
4. **Đặt đơn.** API đối chiếu toàn bộ giỏ với giá và tồn kho hiện hành. Nếu có thay đổi ảnh hưởng đến đơn, khách cần cập nhật giỏ và xác nhận lại. Khi thành công, hệ thống lưu tên và giá sách lúc mua, tạo đơn chờ xác nhận, trừ tồn kho, ghi nhật ký và dọn giỏ trong cùng một giao dịch.
5. **Theo dõi đơn.** Mục **Đơn mua** hiển thị đơn mới nhất trước và hỗ trợ tìm theo mã đơn, tên sách hoặc lọc trạng thái. Mở **Chi tiết đơn hàng** để xem từng cuốn, thành tiền, địa chỉ và hành trình theo thời gian. Khách chỉ được hủy đơn đang chờ xác nhận và chưa thu tiền. Khi hủy, hệ thống hoàn số lượng từng sách vào kho một lần.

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
| Đang giao | Xác nhận đã giao và kiểm tra thanh toán | Hoàn thành |
| Đang giao | Báo giao thất bại và ghi lý do | Giao thất bại |
| Giao thất bại | Thử giao lại | Đang giao |
| Giao thất bại | Chuyển hàng về kho | Đang hoàn về |
| Đang hoàn về | Nhận đủ kiện, kiểm đếm và xác nhận | Đã nhận hoàn |
| Chờ xác nhận hoặc đã xác nhận | Nhập lý do và xác nhận hủy | Đã hủy |

Hệ thống đã trừ kho khi khách đặt hàng. Các bước xác nhận và giao hàng không trừ thêm. Hủy đơn trước khi giao sẽ hoàn kho một lần. Mỗi lần chuyển trạng thái đều lưu thời gian và tài khoản thực hiện. Khách có thể kiểm tra trạng thái mới trong **Đơn mua**.

Khi giao thất bại, nhân viên chọn giao lại hoặc chuyển hàng về. Cả hai thao tác đều giữ nguyên tồn kho và chưa ghi nhận doanh thu. Khi nhận đủ kiện, nhập số cuốn còn bán được của từng đầu sách. Nếu có sách hỏng, ghi lý do và chỉ cộng những cuốn đạt yêu cầu. Nhật ký kho lưu kết quả kiểm đếm. Báo cáo đếm đơn nhận hoàn theo ngày nhập lại, tách khỏi đơn hủy và doanh thu. Đơn VNPAY đã thu tiền khi bị hủy hoặc hoàn về sẽ chuyển sang chờ hoàn tiền.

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
| Doanh thu | Tổng thực thu khi giao thành công gồm phí giao, loại đơn đã hoàn tiền khỏi kỳ bán ban đầu. Doanh thu từng sách đã trừ ưu đãi và khoản hoàn từng phần, không gồm phí giao |
| Đơn mới, hoàn thành và hủy | Mỗi chỉ tiêu dùng thời điểm phát sinh sự kiện tương ứng. Một đơn tạo tháng trước và hoàn thành tháng này chỉ đóng góp vào doanh thu và số đơn hoàn thành tháng này |
| Sách bán chạy | Xếp theo số cuốn trong đơn hoàn thành, sau đó theo doanh thu. Giá lấy từ chi tiết đơn lúc mua |
| Doanh thu theo nhân viên | Ghi nhận cho người xác nhận giao thành công |
| Tồn kho | Số cuốn đang bán tại lúc tải báo cáo, phân theo danh mục. Giá trị theo giá bán hiện tại chỉ để tham khảo |
| Tài khoản | Số tài khoản hiện tại theo vai trò, bao gồm cả các tài khoản bị khóa |

## Hướng dẫn chạy trên Windows

Cần .NET 10 SDK, PowerShell 7 và Docker Desktop ở chế độ Linux containers. Mở Docker Desktop và dùng PowerShell tại thư mục chứa `Libero.slnx`.

### 1. Khởi động dữ liệu và API

```powershell
dotnet build Libero.slnx
./dev.ps1
```

Khi chạy bằng `dev.ps1`, mở [Mailpit](http://localhost:18025) để đọc thư thử nghiệm. Mailpit nhận thư ở cổng 11025 và không chuyển thư ra ngoài. Chỉ dùng dữ liệu thử nghiệm vì các thư dùng chung hộp thư cục bộ.

Lần chạy đầu, script tạo mật khẩu trong `.env`, khởi động PostgreSQL tại `127.0.0.1:55432`, áp dụng migration và nạp 24 sách mẫu thuộc 8 danh mục nếu chưa có sách. Chờ API lắng nghe tại `http://localhost:5000` và giữ cửa sổ này mở.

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

## Chạy bản phát hành Windows x64

Trên máy chủ có Docker Compose, dùng thư mục mã nguồn và dừng API phát triển nếu đang dùng cổng 5000. Bản phát hành chạy API .NET 10 và PostgreSQL trong dự án Docker `libero-release`, dùng volume riêng. Cổng cơ sở dữ liệu chỉ mở trong mạng Docker.

### Khởi tạo nhà sách

Chạy một lần trong PowerShell 7. Lưu hai mật khẩu trong trình quản lý mật khẩu và chỉ cấp quyền đọc `.env.release` cho người vận hành.

```powershell
if (Test-Path .env.release) { throw 'Đã có cấu hình phát hành' }
"LIBERO_DB_PASSWORD=$([guid]::NewGuid().ToString('N'))", "LIBERO_INITIAL_ADMIN_PASSWORD=$([guid]::NewGuid().ToString('N'))" | Set-Content .env.release -Encoding ascii
docker compose --env-file .env.release -f compose.release.yaml up -d --build --wait
Invoke-RestMethod http://127.0.0.1:5000/health
```

Khi nhận trạng thái `ready`, đăng nhập bằng `admin` và mật khẩu `LIBERO_INITIAL_ADMIN_PASSWORD`. Tài khoản chỉ được khởi tạo khi bảng người dùng trống. Đổi mật khẩu trong ứng dụng, xóa dòng `LIBERO_INITIAL_ADMIN_PASSWORD` khỏi `.env.release`, rồi chạy lại lệnh `up` ở trên. Giữ nguyên mật khẩu cơ sở dữ liệu. Phiên đăng nhập lưu trong bộ nhớ của một API nên người dùng cần đăng nhập lại khi API khởi động lại.

Admin tạo danh mục và cấp quyền Staff cho tài khoản đã đăng ký. Staff thêm sách và nhập kho trước khi khách mua hàng. Môi trường này không nạp tài khoản hay sách mẫu.

### Cài ứng dụng cho người dùng

Chạy `Libero-1.5.0-x64.msi` bằng tài khoản có quyền cài đặt. Windows Installer đặt ứng dụng trong Program Files và tạo lối tắt Libero trong Start. Gỡ ứng dụng từ Settings → Apps. MSI chỉ cài máy khách. Có thể tạo MSI trên Windows bằng cách chạy `./package.ps1` rồi `./installer.ps1 -Version 1.5.0`. Khi phát hành bản nâng cấp, truyền cùng một giá trị `-Version` cho các bước đóng gói, tạo MSI, kiểm tra và ký. Cập nhật API trước khi cài ứng dụng khách để hiển thị đầy đủ hành trình đơn hàng và xử lý đơn hoàn. Kiểm tra SHA-256 của bộ cài với tệp `.msi.sha256` đi kèm.

Nếu dùng bản di động, giải nén toàn bộ `Libero-1.5.0-win-x64-standalone.zip` rồi mở `Libero.exe`. Gói đã chứa .NET Desktop Runtime. Để tạo lại gói và mã SHA-256 trong thư mục `out`, chạy `./package.ps1` trên Windows có .NET 10 SDK.

Mặc định ứng dụng gọi API cùng máy tại `http://localhost:5000`. Để dùng từ máy khác, cấu hình reverse proxy HTTPS trên máy chủ chuyển tiếp tới `127.0.0.1:5000`. Giữ cổng HTTP ở phạm vi máy chủ. Trên máy khách, thay địa chỉ ví dụ bằng tên miền thực rồi mở ứng dụng từ cùng cửa sổ PowerShell.

```powershell
$env:LIBERO_API_URL = 'https://books.example.org/'
./Libero.exe
```

### Vận hành và cập nhật

API tự áp dụng migration khi khởi động. Sao lưu trước khi cập nhật và kiểm tra khả năng phục hồi trên cơ sở dữ liệu riêng. Lưu bản sao lưu ở nơi bảo mật ngoài kho mã nguồn.

```powershell
$stack = @('--env-file','.env.release','-f','compose.release.yaml')
docker compose @stack exec -T db pg_dump -U libero -Fc -f /tmp/libero.dump libero
if ($LASTEXITCODE) { throw 'Sao lưu thất bại' }
docker compose @stack cp db:/tmp/libero.dump "$HOME/libero-$(Get-Date -Format yyyyMMdd-HHmmss).dump"
docker compose @stack logs --tail 50 api
```

Dùng `docker compose @stack stop` để dừng và `docker compose @stack up -d --build --wait` để cập nhật hoặc khởi động lại. Nhật ký API dùng định dạng JSON. Khi gặp lỗi máy chủ, ghi lại thời điểm và mã `traceId` trong phản hồi để đối chiếu nhật ký.

### Sao lưu tự động và giám sát

Khi khởi động bằng `compose.release.yaml`, dịch vụ `backup` tạo bản sao PostgreSQL đầu tiên sau khi API sẵn sàng. Dịch vụ kiểm tra mỗi 5 phút, tạo bản mới khi bản gần nhất đã đủ 24 giờ và giữ 14 bản mới nhất trong volume `backups`. Chỉ công bố tệp sau khi `pg_dump` thành công và `pg_restore` đọc được danh mục. Tệp dùng giờ UTC. Hãy sao chép định kỳ sang máy khác vì mất ổ đĩa hoặc xóa volume có thể làm mất cả dữ liệu và bản sao lưu.

Dùng biến `$stack` ở phần trên để xem trạng thái, nhật ký, tạo bản sao ngay và xuất bản mới nhất.

```powershell
docker compose @stack ps
docker compose @stack stats --no-stream
docker compose @stack logs --tail 20 monitor backup
docker compose @stack exec -T backup sh /ops/backup.sh now
$latest = @(docker compose @stack exec -T backup ls -t /backups)[0]
docker compose @stack cp "backup:/backups/$latest" "$HOME/$latest"
```

Lệnh `stats` hiển thị CPU, bộ nhớ và lưu lượng từng container. API mặc định dùng tối đa 60 kết nối PostgreSQL cho một tiến trình để chừa dung lượng cho sao lưu và quản trị. Có thể đặt `Maximum Pool Size` trong chuỗi kết nối. Khi thay đổi, tính tổng các nhóm kết nối theo số tiến trình và đối chiếu với `max_connections` của PostgreSQL.

Dịch vụ `monitor` kiểm tra PostgreSQL, API và tuổi bản sao lưu mỗi 30 giây. Xem nhật ký để phân biệt `db_down`, `api_down` và `backup_missing_or_stale` (thiếu bản sao hoặc đã đủ 25 giờ). Docker hiển thị `unhealthy` sau các lần kiểm tra lỗi liên tiếp. Cảnh báo được ghi tại máy chủ. Khi lỗi, xem thêm nhật ký dịch vụ tương ứng, kiểm tra dung lượng ổ đĩa và xác nhận trạng thái trở về `healthy` sau khi xử lý.

Để kiểm tra phục hồi, dùng tên cơ sở dữ liệu mới và giữ nguyên cơ sở dữ liệu đang chạy. Lệnh dưới đây tạo một bản phục hồi riêng để đối chiếu.

```powershell
$check = 'restore_' + [guid]::NewGuid().ToString('N')
docker compose @stack exec -T backup createdb $check
if ($LASTEXITCODE) { throw 'Không tạo được cơ sở dữ liệu kiểm tra' }
docker compose @stack exec -T backup pg_restore -e -d $check "/backups/$latest"
if ($LASTEXITCODE) { throw 'Phục hồi thất bại' }
docker compose @stack exec -T backup psql -d $check -c 'SELECT count(*) FROM "Orders"'
```

## Phát hành và triển khai qua HTTPS

### Ký bộ cài trên Windows

Cài Windows SDK có SignTool. Sau khi tạo MSI, dùng chứng thư Code Signing còn hạn có khóa riêng trong Current User → Personal. Cấu hình biến môi trường `LIBERO_SIGNER` bằng thumbprint của chứng thư và `LIBERO_TIMESTAMP_URL` bằng URL HTTPS của dịch vụ đóng dấu thời gian RFC 3161 do nhà cung cấp chỉ định.

```powershell
./sign-msi.ps1 -Thumbprint $env:LIBERO_SIGNER -TimestampUrl $env:LIBERO_TIMESTAMP_URL
./installer-tests.ps1 -Variant signed
```

Phát hành tệp `out/Libero-1.5.0-x64-signed.msi` kèm mã SHA-256 sau khi xác minh chữ ký và dấu thời gian. Lệnh `./sign-msi.ps1 -TestOnly` tạo bản `-TEST.msi` bằng chứng thư tạm, không có dấu thời gian và không được Windows tin cậy. Chỉ dùng bản này để kiểm thử.

### Chuẩn bị máy chủ

Để bật VNPAY, khai báo `LIBERO_VNPAY_MERCHANT`, `LIBERO_VNPAY_SECRET` và `LIBERO_VNPAY_RETURN_URL` trong môi trường máy chủ. URL trả về là `https://<tên-miền>/api/vnpay/return`. Đăng ký URL thông báo `https://<tên-miền>/api/vnpay/ipn` với VNPAY. Mặc định dùng sandbox. Chỉ đặt `LIBERO_VNPAY_LIVE=true` sau khi đã kiểm thử với thông tin merchant và chuyển sang cấu hình chính thức. Không đưa khóa vào Git hoặc bộ cài.

Để gửi thư tài khoản và đơn hàng qua Docker Compose, đặt `LIBERO_SMTP_HOST`, `LIBERO_SMTP_PORT`, `LIBERO_SMTP_USER`, `LIBERO_SMTP_PASSWORD` và `LIBERO_MAIL_FROM` trong môi trường riêng của máy chủ. Cổng 465 dùng TLS ngay khi kết nối, các cổng khác dùng STARTTLS. Giữ thông tin đăng nhập ngoài Git. Cấu hình này độc lập với email cảnh báo vận hành.

Dùng máy Linux chạy Docker Compose hỗ trợ `!reset` và `!override`. Trỏ DNS của tên miền tới máy chủ, mở cổng TCP 80 và 443 cho Caddy. Mạng nội bộ `172.29.83.0/24` phải còn trống. Lấy mã nguồn nhánh `huong`. Tạo `.env.release` với hai mật khẩu ngẫu nhiên riêng như ở phần khởi tạo nhà sách. Bổ sung ba dòng sau với thông tin thật.

```dotenv
LIBERO_DOMAIN=books.example.org
LIBERO_MAIL_FROM=system@example.org
LIBERO_MAIL_TO=ops@example.org
```

Tạo thư mục riêng `secrets` cạnh `.env.release`. Chỉ người vận hành được đọc cấu hình. Không đưa thông tin đăng nhập vào Git.

- `secrets/rclone.conf` là cấu hình do `rclone config` tạo. Tạo kết nối tới kho ngoài máy chủ, chẳng hạn S3 hoặc WebDAV qua HTTPS. Sau đó tạo remote tên `vault`, loại `crypt`, trỏ đến một thư mục riêng trên kết nối đó. Giữ bản cấu hình cùng mật khẩu mã hóa trong két mật khẩu độc lập để có thể khôi phục khi mất máy chủ. Tệp dùng cú pháp INI, lưu với xuống dòng LF.
- `secrets/smtp.conf` là cấu hình curl cho SMTP có TLS. Dùng tài khoản được phép gửi từ địa chỉ đã khai báo. Thay các giá trị minh họa dưới đây.

```text
url = "smtps://smtp.example.org:465"
user = "system@example.org:APP_PASSWORD"
```

Chạy lệnh sau tại thư mục dự án trên máy chủ.

```sh
sh ops/deploy.sh
```

Caddy quản lý chứng thư HTTPS trong volume `certificates`. API chỉ phục vụ trong mạng Docker. Máy khách đặt `LIBERO_API_URL` theo tên miền HTTPS. Sau lần đăng nhập đầu tiên, đổi mật khẩu Admin, bỏ dòng `LIBERO_INITIAL_ADMIN_PASSWORD` và chạy lại `sh ops/deploy.sh`. Khi vận hành cấu hình công khai, luôn dùng cả hai tệp Compose để tránh chuyển nhầm về cấu hình nội bộ.

```sh
docker compose --env-file .env.release -f compose.release.yaml -f compose.public.yaml logs --tail 30 gateway offsite alerts
```

### Sao lưu ngoài máy và email

Dịch vụ `offsite` quét các bản sao mỗi 5 phút. Sau khi tải lên, dịch vụ đọc lại dữ liệu qua remote mã hóa và đối chiếu trước khi ghi nhận thành công. Xóa bản cũ trên máy chủ không xóa bản đã gửi đi. Cấu hình thời hạn lưu, phiên bản và quyền xóa tại nhà cung cấp lưu trữ. Nếu đổi kho, cần tạo lại các biên nhận trong volume `receipts` cho đích mới.

Trên máy khôi phục có rclone và cấu hình dự phòng, liệt kê bằng `rclone --config secrets/rclone.conf lsf vault:libero`, sau đó dùng `rclone --config secrets/rclone.conf copyto vault:libero/TEN_TEP.dump restored.dump`. Nạp `restored.dump` vào database trống bằng `pg_restore -e` và đối chiếu trước khi chuyển sang sử dụng.

Dịch vụ `alerts` gửi email khi trạng thái thay đổi, bao gồm mất API, lỗi cơ sở dữ liệu, bản sao quá hạn, lỗi đồng bộ, mất HTTPS và phục hồi. Nếu gửi lỗi, dịch vụ thử lại sau 30 giây. Khi toàn bộ máy chủ hoặc đường truyền ngừng hoạt động, cần thêm bộ giám sát độc lập bên ngoài để phát hiện sự cố.
