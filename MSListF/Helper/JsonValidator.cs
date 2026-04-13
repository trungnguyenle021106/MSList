using System.Text.Json;


namespace MSListF.Helper
{
    public static class JsonValidator
    {
        /// <summary>
        /// Kiểm tra một chuỗi string có phải là định dạng JSON hợp lệ hay không.
        /// </summary>
        /// <param name="json">Chuỗi cần kiểm tra</param>
        /// <returns>True nếu hợp lệ, False nếu không hợp lệ hoặc rỗng</returns>
        public static bool IsValid(string? json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return false;
            }

            try
            {
                // Sử dụng JsonDocument để parse thử mà không cần map vào object cụ thể
                using JsonDocument doc = JsonDocument.Parse(json);
                return true;
            }
            catch (JsonException)
            {
                // Nếu có lỗi trong quá trình parse, chứng tỏ string không phải JSON chuẩn
                return false;
            }
        }
    }
}
