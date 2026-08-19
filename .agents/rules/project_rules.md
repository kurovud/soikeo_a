# Nguyên Tắc Phát Triển & Sửa Code Dự Án SoiKeoApp

Bộ quy tắc làm việc nghiêm ngặt áp dụng cho dự án này:

1. **Phân tích trước khi sửa**: Phân tích nguyên nhân lỗi và xác định chính xác file liên quan trước khi tiến hành chỉnh sửa code.
2. **Không tự động refactor**: Tuyệt đối không tự ý refactor toàn project hoặc refactor các phần không được yêu cầu.
3. **Không tự động optimize / redesign**: Không tự thiết kế lại kiến trúc (redesign architecture) hoặc tối ưu hóa không cần thiết.
4. **Chỉ sửa file liên quan**: Không đụng chạm hay chỉnh sửa các file không liên quan trực tiếp tới yêu cầu.
5. **Thay đổi tối thiểu (Minimal changes)**: Chỉ thực hiện những thay đổi nhỏ nhất, tối thiểu cần thiết để giải quyết vấn đề.
6. **Ưu tiên tránh conflict**: Đảm bảo các thay đổi tối đa an toàn, cục bộ, tránh xung đột (conflict) khi làm việc nhóm và khi teammate pull/push code.
7. **Không đổi tên tùy tiện**: Giữ nguyên tên component, class, function, method, variable ngoại trừ trường hợp bắt buộc phải đổi.
8. **Bảo vệ config & dependencies**: Không sửa `package.json`, `docker`, `prisma`, `.csproj`, global CSS hay file cấu hình (`config.json`, v.v.) nếu người dùng không yêu cầu trực tiếp.
9. **Xác nhận khi sửa nhiều file**: Nếu cần sửa nhiều file, phải liệt kê danh sách các file cần sửa trước và chờ người dùng xác nhận.
10. **Giữ nguyên style & structure**: Tôn trọng và giữ nguyên logic, coding style và cấu trúc hiện tại của dự án.
11. **Không tạo code thừa**: Không tạo placeholder, backoffice-only component hoặc hidden logic nếu người dùng không yêu cầu.
12. **Sửa UI/Live chat chính xác**: Khi sửa live chat hoặc giao diện UI, chỉ sửa đúng phần liên quan trực tiếp.
13. **Tránh cách tiếp cận diện rộng**: Không áp dụng phương pháp "fix all issues" hoặc "refactor entire project".
14. **Sửa cục bộ & an toàn**: Ưu tiên sửa cục bộ (local scope), an toàn và dễ merge.
15. **Hạn chế conflict cho teammate**: Đảm bảo teammate khi pull về có khả năng bị conflict thấp nhất có thể.
16. **Phân tích khi chưa chắc chắn**: Nếu chưa chắc chắn file nào cần sửa, chỉ tiến hành phân tích và báo cáo, không tự động viết code.
17. **Không sửa hàng loạt**: Tuyệt đối không tự ý sửa hàng loạt file trong project.
