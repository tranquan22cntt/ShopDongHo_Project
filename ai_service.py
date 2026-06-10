# ai_service.py
from fastapi import FastAPI
from pydantic import BaseModel
from typing import List, Optional
import uvicorn

app = FastAPI(title="Royal Timepieces AI Brain")

# Cấu hình lại Model nhận đúng cả chữ VIẾT HOA từ C# gửi sang
class ProductItem(BaseModel):
    id: Optional[int] = None
    name: Optional[str] = ""
    price: Optional[float] = 0.0
    imageUrl: Optional[str] = ""
    
    # Cú pháp đặc biệt của Pydantic giúp nhận diện thuộc tính không phân biệt hoa thường
    class Config:
        populate_by_name = True

class ChatRequest(BaseModel):
    message: str
    products: List[ProductItem]

@app.post("/ai/consult")
def consult_watch(request: ChatRequest):
    user_msg = request.message.lower()
    products = request.products
    
    # 1. Thuật toán phân loại ý định (Intent Classify)
    is_asking_gold = "vàng" in user_msg or "gold" in user_msg
    is_asking_leather = "dây da" in user_msg or "da" in user_msg
    is_asking_luxury = "sang trọng" in user_msg or "cao cấp" in user_msg or "rolex" in user_msg or "cartier" in user_msg
    
    # Xử lý khoảng giá
    max_price = 999999999.0
    min_price = 0.0
    
    if "dưới 5 triệu" in user_msg or "dưới 5tr" in user_msg:
        max_price = 5000000.0
    elif "dưới 10 triệu" in user_msg or "dưới 10tr" in user_msg:
        max_price = 10000000.0
    elif "trên 10 triệu" in user_msg or "trên 10tr" in user_msg:
        min_price = 10000000.0

    # 2. Thuật toán gợi ý sản phẩm
    matched_products = []
    for p in products:
        # Né trường hợp sản phẩm bị null tên hoặc giá
        if not p.name:
            continue
            
        score = 0
        p_name_lower = p.name.lower()
        
        if is_asking_gold and ("vàng" in p_name_lower or "gold" in p_name_lower):
            score += 2
        if is_asking_leather and "da" in p_name_lower:
            score += 2
        if is_asking_luxury and ("rolex" in p_name_lower or "cartier" in p_name_lower or p.price > 20000000):
            score += 2
            
        # Kiểm tra bộ lọc giá cứng
        if p.price >= min_price and p.price <= max_price:
            # Nếu có điểm bắt trúng từ khóa HOẶC khách chỉ hỏi chung chung về giá
            if score > 0 or min_price > 0 or max_price < 999999999.0:
                matched_products.append((p, score))

    # Sắp xếp theo điểm số ưu tiên cao nhất
    matched_products.sort(key=lambda x: x[1], reverse=True)
    final_products = [item[0] for item in matched_products[:3]]

    # 3. Tự động sinh câu trả lời bằng HTML đổ về Boxchat
    if final_products:
        reply = f"Dạ, hệ thống AI vừa lọc trong kho của Royal Timepieces và tìm thấy các mẫu phù hợp với tiêu chí <strong>'{request.message}'</strong> của bạn:<br/><br/>"
        for p in final_products:
            # Format giá tiền hiển thị đẹp mắt
            formatted_price = f"{p.price:,.0f}".replace(",", ".")
            reply += f"🔹 <strong>{p.name}</strong><br/>"
            reply += f"💰 Giá: {formatted_price} VNĐ<br/>"
            if p.imageUrl:
                reply += f"<img src='{p.imageUrl}' width='90' class='my-2 rounded shadow-sm'/><br/>"
            
            # ĐÃ SỬA: Đổi từ /Home/Details sang /Products/Details thành công
            reply += f"<a href='/Products/Details/{p.id}' class='btn btn-sm btn-outline-warning text-dark fw-bold my-1 px-3 rounded-pill'>Xem chi tiết</a><br/><br/>"
        reply += "Bạn có muốn xem thêm dòng sản phẩm nào nữa không ạ?"
    else:
        reply = f"Dạ, hiện tại Royal Timepieces chưa có sẵn mẫu nào khớp chính xác với yêu cầu '{request.message}'. Bạn có muốn tham khảo các mẫu bán chạy khác không?"

    return {"reply": reply}

if __name__ == "__main__":
    uvicorn.run(app, host="127.0.0.1", port=8000)