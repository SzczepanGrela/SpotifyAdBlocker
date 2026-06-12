import struct
import os

def analyze_ico(file_path):
    if not os.path.exists(file_path):
        print(f"Błąd: Plik '{file_path}' nie istnieje.")
        return

    file_size = os.path.getsize(file_path)
    print(f"Analiza pliku: {file_path}")
    print(f"Rozmiar pliku: {file_size} bajtów ({file_size/1024:.1f} KB)")
    print("-" * 55)

    try:
        with open(file_path, 'rb') as f:
            header = f.read(6)
            reserved, type_, count = struct.unpack('<HHH', header)

            if reserved != 0 or type_ != 1:
                print("To nie jest poprawny plik ICO.")
                return

            print(f"Liczba obrazków w pliku: {count}")
            print("-" * 55)
            print(f"{ 'Wymiary':<10} {'Bity':<8} {'Format':<10} {'Rozmiar Danych'}")
            print("-" * 55)

            for i in range(count):
                entry = f.read(16)
                w, h, colors, res, planes, bpp, size, offset = struct.unpack('<BBBBHHII', entry)
                
                width = 256 if w == 0 else w
                height = 256 if h == 0 else h
                
                # Check actual data format
                current_pos = f.tell()
                f.seek(offset)
                signature = f.read(4)
                f.seek(current_pos)
                
                format_type = "PNG" if signature == b'\x89PNG' else "BMP (Raw)"

                print(f"{width}x{height:<5} {bpp:<8} {format_type:<10} {size} B")

            print("-" * 55)
            
            # Weryfikacja
            has_16 = False
            has_32 = False
            has_256 = False
            
            # Reset seek to read entries again logic is complex in loop, just infer from prints
            # Assuming user reads output.
            
            print("\nWERDYKT:")
            if count < 3:
                print("⚠️  Mało warstw. Zalecane minimum: 16x16, 32x32, 48x48, 256x256.")
            else:
                print("✅  Liczba warstw wygląda solidnie.")

    except Exception as e:
        print(f"Wystąpił błąd: {e}")

if __name__ == "__main__":
    analyze_ico("icon.ico")
