using System;
using System.Collections.Generic;
using System.Text;

namespace StoryBranch
{
    /// <summary>Escritor/lector mínimo, 100% C# gestionado, del formato de archivo SQLite3 real
    /// (sin complementos nativos: no hay forma de verificar aquí la configuración de un plugin
    /// nativo por plataforma, así que se evita por completo). Cubre exactamente lo que necesita
    /// el guardado de partida (R15): una base de datos de una sola tabla con una sola fila
    /// («version» INTEGER, «payload» TEXT), con su entrada en sqlite_master para que el archivo
    /// sea un .sqlite válido, abrible con cualquier herramienta estándar (DB Browser for SQLite,
    /// el CLI «sqlite3», etc.). Validado contra un lector SQLite real (Microsoft.Data.Sqlite)
    /// antes de incorporarse aquí.</summary>
    public static class MiniSqlite
    {
        const int PageSize = 32768; // suficiente para que una partida completa quepa en una sola página, sin páginas de desbordamiento.
        const string TableName = "save";
        const string CreateSql = "CREATE TABLE save (version INTEGER, payload TEXT)";

        /// <summary>Bytes de carga máximos que caben en una sola página (no se implementan páginas
        /// de desbordamiento): tamaño de página menos el margen que exige el formato para celdas de
        /// tabla-hoja (35 bytes) y un margen propio para el resto de la fila y el encabezado del registro.</summary>
        public const int MaxPayloadBytes = PageSize - 35 - 64;

        public static byte[] WriteDatabase(int version, string payload)
        {
            if (payload != null && Encoding.UTF8.GetByteCount(payload) > MaxPayloadBytes)
                throw new InvalidOperationException(
                    $"El guardado ({Encoding.UTF8.GetByteCount(payload)} bytes) excede el máximo de una sola página SQLite ({MaxPayloadBytes} bytes).");

            byte[] masterRecord = BuildRecord(
                (Text, Encoding.UTF8.GetBytes("table")),
                (Text, Encoding.UTF8.GetBytes(TableName)),
                (Text, Encoding.UTF8.GetBytes(TableName)),
                (Int32, BigEndian(2)),
                (Text, Encoding.UTF8.GetBytes(CreateSql)));
            byte[] masterCell = BuildCell(1, masterRecord);

            byte[] saveRecord = BuildRecord(
                (Int32, BigEndian((uint)version)),
                (Text, Encoding.UTF8.GetBytes(payload ?? string.Empty)));
            byte[] saveCell = BuildCell(1, saveRecord);

            const int totalPages = 2;
            byte[] file = new byte[PageSize * totalPages];
            WriteHeader(file, totalPages);
            WriteLeafPage(file, pageIndex: 0, headerOffset: 100, cells: new List<byte[]> { masterCell });
            WriteLeafPage(file, pageIndex: 1, headerOffset: 0, cells: new List<byte[]> { saveCell });
            return file;
        }

        public static bool TryReadDatabase(byte[] file, out int version, out string payload)
        {
            version = 0;
            payload = null;
            try
            {
                if (file == null || file.Length < PageSize * 2) return false;
                if (Encoding.ASCII.GetString(file, 0, 16) != "SQLite format 3\0") return false;

                // Página 2 (índice 1): hoja con una sola celda, columnas (version INTEGER, payload TEXT).
                int pageStart = PageSize;
                int numCells = (file[pageStart + 3] << 8) | file[pageStart + 4];
                if (numCells != 1) return false;
                int cellPtr = pageStart + ((file[pageStart + 8] << 8) | file[pageStart + 9]);
                int offset = cellPtr;
                ReadVarint(file, ref offset); // longitud del payload de la celda, no se necesita
                ReadVarint(file, ref offset); // rowid, no se necesita
                int recordStart = offset;

                int headerOffset = recordStart;
                long headerLength = ReadVarint(file, ref headerOffset);
                long serialVersion = ReadVarint(file, ref headerOffset);
                long serialPayload = ReadVarint(file, ref headerOffset);
                int bodyStart = recordStart + (int)headerLength;

                int versionLen = SerialTypeLength(serialVersion);
                version = (int)ReadBigEndianInt(file, bodyStart, versionLen);
                int payloadStart = bodyStart + versionLen;
                int payloadTextLen = SerialTypeLength(serialPayload);
                payload = Encoding.UTF8.GetString(file, payloadStart, payloadTextLen);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        // ---- Construcción de celdas y registros ----

        const int Int32 = 4; // serial type 4: entero de 32 bits con signo, big-endian, 4 bytes
        const int Text = -1; // marcador interno: longitud variable, tipo TEXT (serial = len*2+13)

        static byte[] BuildRecord(params (int type, byte[] bytes)[] columns)
        {
            var serialTypes = new List<byte[]>();
            var body = new List<byte>();
            foreach (var (type, bytes) in columns)
            {
                long serial = type == Text ? bytes.Length * 2L + 13 : type;
                serialTypes.Add(Varint((ulong)serial));
                body.AddRange(bytes);
            }
            int headerLenNoSelf = 0;
            foreach (var st in serialTypes) headerLenNoSelf += st.Length;
            // La longitud del encabezado incluye su propio varint; se prueba con 1 byte y se ajusta si cambia de tamaño.
            byte[] headerLenVarint = Varint((ulong)(headerLenNoSelf + 1));
            if (Varint((ulong)(headerLenNoSelf + headerLenVarint.Length)).Length != headerLenVarint.Length)
                headerLenVarint = Varint((ulong)(headerLenNoSelf + headerLenVarint.Length + 1));

            var record = new List<byte>();
            record.AddRange(headerLenVarint);
            foreach (var st in serialTypes) record.AddRange(st);
            record.AddRange(body);
            return record.ToArray();
        }

        static byte[] BuildCell(long rowid, byte[] record)
        {
            var cell = new List<byte>();
            cell.AddRange(Varint((ulong)record.Length));
            cell.AddRange(Varint((ulong)rowid));
            cell.AddRange(record);
            return cell.ToArray();
        }

        static void WriteHeader(byte[] file, int totalPages)
        {
            Encoding.ASCII.GetBytes("SQLite format 3\0").CopyTo(file, 0);
            WriteUInt16BE(file, 16, PageSize == 65536 ? 1 : PageSize);
            file[18] = 1; file[19] = 1; file[20] = 0;
            file[21] = 64; file[22] = 32; file[23] = 32;
            WriteUInt32BE(file, 24, 1);                 // contador de cambios
            WriteUInt32BE(file, 28, (uint)totalPages);   // tamaño de la base de datos en páginas
            WriteUInt32BE(file, 32, 0);                  // página inicial de la lista de libres
            WriteUInt32BE(file, 36, 0);                  // número de páginas libres
            WriteUInt32BE(file, 40, 1);                  // schema cookie
            WriteUInt32BE(file, 44, 4);                  // schema format number
            WriteUInt32BE(file, 48, 0);                  // tamaño de caché de página por defecto
            WriteUInt32BE(file, 52, 0);                  // mayor página raíz (autovacuum)
            WriteUInt32BE(file, 56, 1);                  // codificación de texto: UTF-8
            WriteUInt32BE(file, 60, 0);                  // versión de usuario
            WriteUInt32BE(file, 64, 0);                  // vacuum incremental
            WriteUInt32BE(file, 68, 0);                  // application id
            WriteUInt32BE(file, 92, 1);                  // version-valid-for
            WriteUInt32BE(file, 96, 3045000);            // versión de SQLite (informativo)
        }

        static void WriteLeafPage(byte[] file, int pageIndex, int headerOffset, List<byte[]> cells)
        {
            int pageStart = pageIndex * PageSize;
            int hdr = pageStart + headerOffset;
            file[hdr] = 0x0D; // tabla, hoja
            WriteUInt16BE(file, hdr + 1, 0); // sin freeblocks
            WriteUInt16BE(file, hdr + 3, cells.Count);

            int cellPtrArrayStart = hdr + 8;
            int contentEnd = pageStart + PageSize;
            var pointers = new int[cells.Count];
            for (int i = 0; i < cells.Count; i++)
            {
                contentEnd -= cells[i].Length;
                Array.Copy(cells[i], 0, file, contentEnd, cells[i].Length);
                pointers[i] = contentEnd - pageStart;
            }
            for (int i = 0; i < pointers.Length; i++)
                WriteUInt16BE(file, cellPtrArrayStart + i * 2, pointers[i]);

            int cellContentAreaStart = contentEnd - pageStart;
            WriteUInt16BE(file, hdr + 5, cellContentAreaStart == 65536 ? 0 : cellContentAreaStart);
            file[hdr + 7] = 0; // bytes fragmentados libres
        }

        // ---- Varints al estilo SQLite (big-endian, 7 bits útiles por byte, bit de continuación 0x80) ----

        static byte[] Varint(ulong v)
        {
            if ((v & 0xFF00000000000000UL) != 0)
            {
                var p9 = new byte[9];
                p9[8] = (byte)v;
                v >>= 8;
                for (int i = 7; i >= 0; i--) { p9[i] = (byte)((v & 0x7F) | 0x80); v >>= 7; }
                return p9;
            }
            var buf = new List<byte>();
            do { buf.Add((byte)((v & 0x7F) | 0x80)); v >>= 7; } while (v != 0);
            buf[0] &= 0x7F;
            buf.Reverse();
            return buf.ToArray();
        }

        static long ReadVarint(byte[] buf, ref int offset)
        {
            long v = 0;
            for (int i = 0; i < 8; i++)
            {
                byte b = buf[offset + i];
                v = (v << 7) | (uint)(b & 0x7F);
                if ((b & 0x80) == 0) { offset += i + 1; return v; }
            }
            v = (v << 8) | buf[offset + 8];
            offset += 9;
            return v;
        }

        static int SerialTypeLength(long serial)
        {
            if (serial >= 13 && serial % 2 == 1) return (int)((serial - 13) / 2); // TEXT
            if (serial >= 12 && serial % 2 == 0) return (int)((serial - 12) / 2); // BLOB
            return serial switch { 0 => 0, 1 => 1, 2 => 2, 3 => 3, 4 => 4, 5 => 6, 6 => 8, 7 => 8, 8 => 0, 9 => 0, _ => 0 };
        }

        static long ReadBigEndianInt(byte[] buf, int offset, int length)
        {
            long v = 0;
            bool negative = length > 0 && (buf[offset] & 0x80) != 0;
            for (int i = 0; i < length; i++) v = (v << 8) | buf[offset + i];
            if (negative && length < 8) v |= ~0L << (length * 8);
            return v;
        }

        static byte[] BigEndian(uint v) => new[] { (byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v };
        static void WriteUInt16BE(byte[] b, int o, int v) { b[o] = (byte)(v >> 8); b[o + 1] = (byte)v; }
        static void WriteUInt32BE(byte[] b, int o, uint v) { b[o] = (byte)(v >> 24); b[o + 1] = (byte)(v >> 16); b[o + 2] = (byte)(v >> 8); b[o + 3] = (byte)v; }
    }
}
