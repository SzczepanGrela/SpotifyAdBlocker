import struct
import os

def extract_16px_icon(icon_path, output_path):
    if not os.path.exists(icon_path):
        print("Brak pliku icon.ico")
        return

    try:
        with open(icon_path, 'rb') as f:
            # Header
            header = f.read(6)
            reserved, type_, count = struct.unpack('<HHH', header)
            
            # Find 16x16 entry
            target_entry = None
            target_offset = 0
            target_size = 0
            
            print(f"Szukanie warstwy 16x16 w {count} warstwach...")
            
            for i in range(count):
                entry = f.read(16)
                w, h, colors, res, planes, bpp, size, offset = struct.unpack('<BBBBHHII', entry)
                
                width = 256 if w == 0 else w
                height = 256 if h == 0 else h
                
                print(f"- Warstwa {i+1}: {width}x{height}, {bpp} bitów")
                
                if width == 16 and height == 16 and bpp == 32:
                    target_entry = entry
                    target_offset = offset
                    target_size = size
                    print("  -> ZNALEZIONO idealną warstwę 16x16 (32-bit)!")
                    break
            
            if target_offset > 0:
                f.seek(target_offset)
                png_data = f.read(target_size)
                
                # Check PNG signature
                if png_data.startswith(b'\x89PNG'):
                    with open(output_path, 'wb') as out:
                        out.write(png_data)
                    print(f"\nSUKCES: Wyodrębniono ikonę do '{output_path}'.")
                    print("Otwórz ten plik i zobacz czy jest czytelny w powiększeniu.")
                else:
                    print("\nOSTRZEŻENIE: Warstwa 16x16 jest zapisana jako surowa mapa bitowa (BMP), a nie PNG.")
                    print("To normalne dla starych formatów, ale trudniej podejrzeć bez konwersji.")
                    # BMP header fixup is complex, assuming PNG for modern icons mostly
            else:
                print("\nBŁĄD: Nie znaleziono warstwy 16x16 32-bit.")

    except Exception as e:
        print(f"Błąd: {e}")

if __name__ == "__main__":
    extract_16px_icon("icon.ico", "debug_icon_16x16.png")
