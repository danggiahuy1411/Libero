using Libero.Shared.DTOs;
using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Windows;

namespace Libero.Views;

public partial class EmailWindow : Window
{
    private readonly HttpClient http;
    private readonly bool reset;

    public EmailWindow(HttpClient client, bool resetPassword)
    {
        InitializeComponent();
        http = client;
        reset = resetPassword;
        Owner = Application.Current.MainWindow;
        Title = reset ? "Đặt lại mật khẩu" : "Xác minh email";
        Passwords.Visibility = reset ? Visibility.Visible : Visibility.Collapsed;
        Email.IsReadOnly = !reset;
        Message.Text = "Có thể yêu cầu mã mới sau 60 giây.";
        if (!reset) Loaded += async (_, _) => await Run(async () =>
        {
            var state = await http.GetFromJsonAsync<EmailState>("api/auth/email");
            Email.Text = state?.Email ?? "";
            if (state?.Verified == true || Email.Text.Length == 0)
                Finish(state?.Verified == true ? "Email đã xác minh." : "Hãy lưu email trong hồ sơ trước.");
        });
    }

    private void Finish(string text)
    {
        Message.Text = text;
        Send.IsEnabled = Submit.IsEnabled = false;
        Code.Clear();
        NewPassword.Clear();
        Repeat.Clear();
    }

    private async Task Run(Func<Task> action)
    {
        Form.IsEnabled = false;
        try { await action(); }
        catch (HttpRequestException ex)
        {
            Message.Text = ex.StatusCode switch
            {
                HttpStatusCode.TooManyRequests => "Quá nhiều yêu cầu. Vui lòng chờ một phút.",
                HttpStatusCode.ServiceUnavailable => "Dịch vụ email chưa sẵn sàng.",
                HttpStatusCode.BadRequest => "Kiểm tra email, mã xác nhận và thời hạn của mã.",
                HttpStatusCode.Conflict => "Email đã được sử dụng hoặc hồ sơ đã thay đổi.",
                _ => "Không thể kết nối dịch vụ tài khoản."
            };
        }
        catch (TaskCanceledException) { Message.Text = "Hết thời gian chờ. Vui lòng thử lại."; }
        finally { Form.IsEnabled = true; }
    }

    private async void Request(object sender, RoutedEventArgs e) => await Run(async () =>
    {
        if (!new EmailAddressAttribute().IsValid(Email.Text.Trim()))
        {
            Message.Text = "Nhập địa chỉ email hợp lệ.";
            return;
        }
        using var response = reset
            ? await http.PostAsJsonAsync("api/auth/forgot-password", new EmailRequest(Email.Text.Trim()))
            : await http.PostAsync("api/auth/verify-email/request", null);
        response.EnsureSuccessStatusCode();
        Message.Text = reset ? "Nếu email đã xác minh, bạn sẽ nhận được mã. Kiểm tra cả thư rác."
            : "Kiểm tra hộp thư. Nếu chưa nhận được mã, thử gửi lại sau 60 giây.";
    });

    private async void Confirm(object sender, RoutedEventArgs e) => await Run(async () =>
    {
        if (reset && (NewPassword.Password.Length < 8 || NewPassword.Password != Repeat.Password))
        {
            Message.Text = "Mật khẩu cần ít nhất 8 ký tự và hai lần nhập phải giống nhau.";
            return;
        }
        using var response = reset
            ? await http.PostAsJsonAsync("api/auth/reset-password", new PasswordReset(Email.Text.Trim(), Code.Text, NewPassword.Password))
            : await http.PostAsJsonAsync("api/auth/verify-email", new VerifyEmail(Code.Text));
        response.EnsureSuccessStatusCode();
        Finish(reset ? "Mật khẩu đã đổi. Đăng nhập bằng mật khẩu mới." : "Đã xác minh email thành công.");
    });
}
