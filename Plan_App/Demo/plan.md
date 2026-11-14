Nói rõ những gì không cần làm, ví dụ “chưa cần xử lý ảnh, chưa cần kết nối camera”, để AI không viết thừa code.
Làm từng vùng một: khung tổng trước, rồi canvas luồng, rồi hộp thoại tham số. Làm như vậy tốt hơn nhiều so với yêu cầu tất cả trong một lần.
Phần canvas kéo thả là phần khó nhất. Bạn nên chỉ định thư viện sẵn có cho AI dùng: Nodify hoặc NodeNetwork với WPF, QtNodes với Qt, React Flow với web.
Lưu ý là bố cục mình viết ở trên dựa theo hiểu biết chung về VM 4.x. Phiên bản bạn đang dùng có thể khác, nên hãy kiểm tra lại theo ảnh thật.