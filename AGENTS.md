# Quy Tắc Dự Án SoiKeoApp (AGENTS.md)

Khi làm việc với dự án này, luôn tuân thủ các quy tắc sau:

- **Phân tích nguyên nhân & xác định file**: Phân tích kỹ nguyên nhân lỗi và xác định chính xác file trước khi sửa.
- **Không tự ý refactor / optimize / redesign**: Không refactor toàn project, không tự ý optimize hay thay đổi kiến trúc.
- **Chỉ sửa tối thiểu & đúng file**: Không sửa các file không liên quan, chỉ thay đổi tối thiểu cần thiết để fix lỗi.
- **Tránh conflict khi làm việc nhóm**: Giữ thay đổi ở mức cục bộ, an toàn, đảm bảo dễ merge và giảm thiểu xung đột khi teammate pull/push code.
- **Không đổi tên vô lý**: Giữ nguyên tên component, function, variable, class nếu không thực sự cần thiết.
- **Bảo vệ config**: Không sửa các file cấu hình, `package.json`, `docker`, `prisma`, `.csproj`, global CSS hay `config.json` nếu người dùng không yêu cầu.
- **Liệt kê và chờ xác nhận**: Nếu cần sửa nhiều file, phải liệt kê danh sách file trước và chờ người dùng xác nhận.
- **Giữ nguyên logic & structure**: Tôn trọng cấu trúc và phong cách code hiện tại của dự án.
- **Không tạo code thừa**: Không tạo placeholder, backoffice component hay hidden logic nếu không được yêu cầu.
- **Chỉ phân tích nếu chưa chắc chắn**: Nếu chưa xác định chắc chắn file cần sửa, chỉ phân tích và trả lời, không tự ý viết code.
- **Không sửa hàng loạt**: Tuyệt đối không tự ý sửa hàng loạt file.
