using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace CajasPop
{
    // =====================================================================
    //  MP4 con Media Foundation (codificador H.264 que ya trae Windows)
    // =====================================================================
    [ComImport, Guid("44ae0fa8-ea31-4109-8d2e-4cae4997c555"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMFMediaType
    {
        [PreserveSig] int GetItem(); [PreserveSig] int GetItemType(); [PreserveSig] int CompareItem(); [PreserveSig] int Compare();
        [PreserveSig] int GetUINT32(); [PreserveSig] int GetUINT64(); [PreserveSig] int GetDouble(); [PreserveSig] int GetGUID();
        [PreserveSig] int GetStringLength(); [PreserveSig] int GetString(); [PreserveSig] int GetAllocatedString(); [PreserveSig] int GetBlobSize();
        [PreserveSig] int GetBlob(); [PreserveSig] int GetAllocatedBlob(); [PreserveSig] int GetUnknown(); [PreserveSig] int SetItem();
        [PreserveSig] int DeleteItem(); [PreserveSig] int DeleteAllItems();
        [PreserveSig] int SetUINT32([In] ref Guid key, int valor);
        [PreserveSig] int SetUINT64([In] ref Guid key, long valor);
        [PreserveSig] int SetDouble();
        [PreserveSig] int SetGUID([In] ref Guid key, [In] ref Guid valor);
        [PreserveSig] int SetString(); [PreserveSig] int SetBlob(); [PreserveSig] int SetUnknown(); [PreserveSig] int LockStore();
        [PreserveSig] int UnlockStore(); [PreserveSig] int GetCount(); [PreserveSig] int GetItemByIndex(); [PreserveSig] int CopyAllItems();
        [PreserveSig] int GetMajorType(); [PreserveSig] int IsCompressedFormat(); [PreserveSig] int IsEqual(); [PreserveSig] int GetRepresentation(); [PreserveSig] int FreeRepresentation();
    }

    [ComImport, Guid("045FA593-8799-42b8-BC8D-8968C6453507"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMFMediaBuffer
    {
        [PreserveSig] int Lock(out IntPtr buffer, out int maxLen, out int curLen);
        [PreserveSig] int Unlock();
        [PreserveSig] int GetCurrentLength(out int len);
        [PreserveSig] int SetCurrentLength(int len);
        [PreserveSig] int GetMaxLength(out int len);
    }

    [ComImport, Guid("c40a00f2-b93a-4d80-ae8c-5a1c634f58e4"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMFSample
    {
        [PreserveSig] int GetItem(); [PreserveSig] int GetItemType(); [PreserveSig] int CompareItem(); [PreserveSig] int Compare();
        [PreserveSig] int GetUINT32(); [PreserveSig] int GetUINT64(); [PreserveSig] int GetDouble(); [PreserveSig] int GetGUID();
        [PreserveSig] int GetStringLength(); [PreserveSig] int GetString(); [PreserveSig] int GetAllocatedString(); [PreserveSig] int GetBlobSize();
        [PreserveSig] int GetBlob(); [PreserveSig] int GetAllocatedBlob(); [PreserveSig] int GetUnknown(); [PreserveSig] int SetItem();
        [PreserveSig] int DeleteItem(); [PreserveSig] int DeleteAllItems(); [PreserveSig] int SetUINT32(); [PreserveSig] int SetUINT64();
        [PreserveSig] int SetDouble(); [PreserveSig] int SetGUID(); [PreserveSig] int SetString(); [PreserveSig] int SetBlob();
        [PreserveSig] int SetUnknown(); [PreserveSig] int LockStore(); [PreserveSig] int UnlockStore(); [PreserveSig] int GetCount();
        [PreserveSig] int GetItemByIndex(); [PreserveSig] int CopyAllItems();
        [PreserveSig] int GetSampleFlags(); [PreserveSig] int SetSampleFlags();
        [PreserveSig] int GetSampleTime(); [PreserveSig] int SetSampleTime(long t);
        [PreserveSig] int GetSampleDuration(); [PreserveSig] int SetSampleDuration(long d);
        [PreserveSig] int GetBufferCount(); [PreserveSig] int GetBufferByIndex(); [PreserveSig] int ConvertToContiguousBuffer();
        [PreserveSig] int AddBuffer(IMFMediaBuffer b);
        [PreserveSig] int RemoveBufferByIndex(); [PreserveSig] int RemoveAllBuffers(); [PreserveSig] int GetTotalLength(); [PreserveSig] int CopyToBuffer();
    }

    [ComImport, Guid("3137f1cd-fe5e-4805-a5d8-fb477448cb3d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMFSinkWriter
    {
        [PreserveSig] int AddStream(IMFMediaType tipo, out int indice);
        [PreserveSig] int SetInputMediaType(int indice, IMFMediaType tipo, IntPtr parametros);
        [PreserveSig] int BeginWriting();
        [PreserveSig] int WriteSample(int indice, IMFSample muestra);
        [PreserveSig] int SendStreamTick(); [PreserveSig] int PlaceMarker(); [PreserveSig] int NotifyEndOfSegment(); [PreserveSig] int Flush();
        [PreserveSig] int DoFinalize();
        [PreserveSig] int GetServiceForStream(); [PreserveSig] int GetStatistics();
    }

    public class EscritorMp4 : IDisposable
    {
        [DllImport("mfplat.dll")] static extern int MFStartup(int version, int flags);
        [DllImport("mfplat.dll")] static extern int MFShutdown();
        [DllImport("mfplat.dll")] static extern int MFCreateMediaType(out IMFMediaType tipo);
        [DllImport("mfplat.dll")] static extern int MFCreateSample(out IMFSample muestra);
        [DllImport("mfplat.dll")] static extern int MFCreateMemoryBuffer(int largo, out IMFMediaBuffer buffer);
        [DllImport("mfreadwrite.dll")] static extern int MFCreateSinkWriterFromURL([MarshalAs(UnmanagedType.LPWStr)] string url, IntPtr byteStream, IntPtr atributos, out IMFSinkWriter escritor);

        static Guid MF_MT_MAJOR_TYPE = new Guid("48eba18e-f8c9-4687-bf11-0a74c9f96a8f");
        static Guid MF_MT_SUBTYPE = new Guid("f7e34c9a-42e8-4714-b74b-cb29d72c35e5");
        static Guid MF_MT_AVG_BITRATE = new Guid("20332624-fb0d-4d9e-bd0d-cbf6786c102e");
        static Guid MF_MT_INTERLACE_MODE = new Guid("e2724bb8-e676-4806-b4b2-a8d6efb44ccd");
        static Guid MF_MT_FRAME_SIZE = new Guid("1652c33d-d6b2-4012-b834-72030849a37d");
        static Guid MF_MT_FRAME_RATE = new Guid("c459a2e8-3d2c-4e44-b132-fee5156c7bb0");
        static Guid MF_MT_PIXEL_ASPECT_RATIO = new Guid("c6376a1e-8d0a-4027-be45-6d9a0ad39bb6");
        static Guid MF_MT_DEFAULT_STRIDE = new Guid("644b4e48-1e02-4516-b0eb-c01ca9d49ac6");
        static Guid MFMediaType_Video = new Guid("73646976-0000-0010-8000-00AA00389B71");
        static Guid MFVideoFormat_H264 = new Guid("34363248-0000-0010-8000-00AA00389B71");
        static Guid MFVideoFormat_RGB32 = new Guid("00000016-0000-0010-8000-00AA00389B71");

        IMFSinkWriter escritor; int flujo; int ancho, alto, fps; long cuadro;

        static void Ok(int hr, string que) { if (hr < 0) throw new Exception(que + " (error 0x" + hr.ToString("X8") + ")"); }

        public EscritorMp4(string ruta, int ancho, int alto, int fps, int bitrate)
        {
            this.ancho = ancho; this.alto = alto; this.fps = fps;
            Ok(MFStartup(0x00020070, 0), "No se pudo iniciar Media Foundation");
            if (File.Exists(ruta)) File.Delete(ruta);
            Ok(MFCreateSinkWriterFromURL(ruta, IntPtr.Zero, IntPtr.Zero, out escritor), "No se pudo crear el archivo MP4");
            IMFMediaType salida; Ok(MFCreateMediaType(out salida), "MediaType");
            Ok(salida.SetGUID(ref MF_MT_MAJOR_TYPE, ref MFMediaType_Video), "tipo");
            Ok(salida.SetGUID(ref MF_MT_SUBTYPE, ref MFVideoFormat_H264), "H264");
            Ok(salida.SetUINT32(ref MF_MT_AVG_BITRATE, bitrate), "bitrate");
            Ok(salida.SetUINT32(ref MF_MT_INTERLACE_MODE, 2), "interlace");
            Ok(salida.SetUINT64(ref MF_MT_FRAME_SIZE, ((long)ancho << 32) | (uint)alto), "tamaño");
            Ok(salida.SetUINT64(ref MF_MT_FRAME_RATE, ((long)fps << 32) | 1), "fps");
            Ok(salida.SetUINT64(ref MF_MT_PIXEL_ASPECT_RATIO, (1L << 32) | 1), "aspecto");
            Ok(escritor.AddStream(salida, out flujo), "AddStream");
            IMFMediaType entrada; Ok(MFCreateMediaType(out entrada), "MediaType");
            Ok(entrada.SetGUID(ref MF_MT_MAJOR_TYPE, ref MFMediaType_Video), "tipo");
            Ok(entrada.SetGUID(ref MF_MT_SUBTYPE, ref MFVideoFormat_RGB32), "RGB32");
            Ok(entrada.SetUINT32(ref MF_MT_INTERLACE_MODE, 2), "interlace");
            Ok(entrada.SetUINT64(ref MF_MT_FRAME_SIZE, ((long)ancho << 32) | (uint)alto), "tamaño");
            Ok(entrada.SetUINT64(ref MF_MT_FRAME_RATE, ((long)fps << 32) | 1), "fps");
            Ok(entrada.SetUINT64(ref MF_MT_PIXEL_ASPECT_RATIO, (1L << 32) | 1), "aspecto");
            Ok(entrada.SetUINT32(ref MF_MT_DEFAULT_STRIDE, ancho * 4), "stride");
            Ok(escritor.SetInputMediaType(flujo, entrada, IntPtr.Zero), "El codificador H.264 de Windows no aceptó el formato");
            Ok(escritor.BeginWriting(), "BeginWriting");
            Marshal.ReleaseComObject(salida); Marshal.ReleaseComObject(entrada);
        }

        public void Cuadro(Bitmap bmp)
        {
            int largo = ancho * alto * 4;
            IMFMediaBuffer buf; Ok(MFCreateMemoryBuffer(largo, out buf), "buffer");
            IntPtr ptr; int max, cur;
            Ok(buf.Lock(out ptr, out max, out cur), "lock");
            BitmapData bd = bmp.LockBits(new Rectangle(0, 0, ancho, alto), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
            byte[] fila = new byte[ancho * 4];
            for (int y = 0; y < alto; y++)
            {
                Marshal.Copy(bd.Scan0 + y * bd.Stride, fila, 0, fila.Length);
                Marshal.Copy(fila, 0, ptr + y * ancho * 4, fila.Length);
            }
            bmp.UnlockBits(bd);
            buf.Unlock();
            buf.SetCurrentLength(largo);
            IMFSample m; Ok(MFCreateSample(out m), "sample");
            m.AddBuffer(buf);
            long dur = 10000000L / fps;
            m.SetSampleTime(cuadro * dur);
            m.SetSampleDuration(dur);
            Ok(escritor.WriteSample(flujo, m), "WriteSample");
            cuadro++;
            Marshal.ReleaseComObject(m); Marshal.ReleaseComObject(buf);
        }

        public void Dispose()
        {
            if (escritor != null)
            {
                int hr = escritor.DoFinalize();
                Marshal.ReleaseComObject(escritor); escritor = null;
                MFShutdown();
                Ok(hr, "No se pudo terminar el video");
            }
        }
    }

    // =====================================================================
    //  GIF animado (codificador propio con paleta "median cut")
    // =====================================================================
    public static class Gif
    {
        public static void Guardar(List<Bitmap> cuadros, int retrasoCentesimas, string ruta)
        {
            int w = cuadros[0].Width, h = cuadros[0].Height;
            List<int[]> px = new List<int[]>();
            foreach (Bitmap b in cuadros) px.Add(Pixeles(b));
            // paleta global con muestras de todos los cuadros
            List<int> muestras = new List<int>();
            for (int f = 0; f < px.Count; f += Math.Max(1, px.Count / 12))
                for (int i = 0; i < px[f].Length; i += 7) muestras.Add(px[f][i]);
            int[] paleta = MedianCut(muestras, 256);
            byte[] mapa = new byte[32768];
            for (int c = 0; c < 32768; c++)
            {
                int r = ((c >> 10) & 31) * 255 / 31, g = ((c >> 5) & 31) * 255 / 31, b = (c & 31) * 255 / 31;
                int mejor = 0, dmin = int.MaxValue;
                for (int k = 0; k < paleta.Length; k++)
                {
                    int pr = (paleta[k] >> 16) & 255, pg = (paleta[k] >> 8) & 255, pb = paleta[k] & 255;
                    int dd = (r - pr) * (r - pr) * 3 + (g - pg) * (g - pg) * 4 + (b - pb) * (b - pb) * 2;
                    if (dd < dmin) { dmin = dd; mejor = k; }
                }
                mapa[c] = (byte)mejor;
            }
            using (FileStream fs = File.Create(ruta))
            using (BinaryWriter bw = new BinaryWriter(fs))
            {
                bw.Write(new[] { (byte)'G', (byte)'I', (byte)'F', (byte)'8', (byte)'9', (byte)'a' });
                bw.Write((short)w); bw.Write((short)h);
                bw.Write((byte)0xF7); bw.Write((byte)0); bw.Write((byte)0);
                for (int k = 0; k < 256; k++)
                {
                    int c = k < paleta.Length ? paleta[k] : 0;
                    bw.Write((byte)((c >> 16) & 255)); bw.Write((byte)((c >> 8) & 255)); bw.Write((byte)(c & 255));
                }
                // repetir infinitamente
                bw.Write(new byte[] { 0x21, 0xFF, 0x0B }); bw.Write(System.Text.Encoding.ASCII.GetBytes("NETSCAPE2.0"));
                bw.Write(new byte[] { 0x03, 0x01, 0x00, 0x00, 0x00 });
                foreach (int[] p in px)
                {
                    bw.Write(new byte[] { 0x21, 0xF9, 0x04, 0x04 }); bw.Write((short)retrasoCentesimas); bw.Write((byte)0); bw.Write((byte)0);
                    bw.Write((byte)0x2C); bw.Write((short)0); bw.Write((short)0); bw.Write((short)w); bw.Write((short)h); bw.Write((byte)0);
                    byte[] indices = new byte[p.Length];
                    for (int i = 0; i < p.Length; i++)
                    {
                        int c = p[i];
                        indices[i] = mapa[(((c >> 19) & 31) << 10) | (((c >> 11) & 31) << 5) | ((c >> 3) & 31)];
                    }
                    bw.Write((byte)8);
                    Lzw(indices, bw);
                    bw.Write((byte)0);
                }
                bw.Write((byte)0x3B);
            }
        }

        static int[] Pixeles(Bitmap b)
        {
            BitmapData bd = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
            int[] r = new int[b.Width * b.Height];
            for (int y = 0; y < b.Height; y++) Marshal.Copy(bd.Scan0 + y * bd.Stride, r, y * b.Width, b.Width);
            b.UnlockBits(bd);
            return r;
        }

        static int[] MedianCut(List<int> colores, int n)
        {
            List<List<int>> cajas = new List<List<int>> { colores };
            while (cajas.Count < n)
            {
                int idx = -1, rango = -1, canal = 0;
                for (int i = 0; i < cajas.Count; i++)
                {
                    if (cajas[i].Count < 2) continue;
                    for (int ch = 0; ch < 3; ch++)
                    {
                        int sh = 16 - ch * 8, mn = 255, mx = 0;
                        foreach (int c in cajas[i]) { int v = (c >> sh) & 255; if (v < mn) mn = v; if (v > mx) mx = v; }
                        int rg = (mx - mn) * (int)Math.Sqrt(cajas[i].Count);
                        if (rg > rango) { rango = rg; idx = i; canal = sh; }
                    }
                }
                if (idx < 0 || rango <= 0) break;
                List<int> caja = cajas[idx];
                int shc = canal;
                caja.Sort((a, b) => ((a >> shc) & 255).CompareTo((b >> shc) & 255));
                int mitad = caja.Count / 2;
                cajas[idx] = caja.GetRange(0, mitad);
                cajas.Add(caja.GetRange(mitad, caja.Count - mitad));
            }
            List<int> pal = new List<int>();
            foreach (List<int> c in cajas)
            {
                if (c.Count == 0) continue;
                long r = 0, g = 0, b = 0;
                foreach (int x in c) { r += (x >> 16) & 255; g += (x >> 8) & 255; b += x & 255; }
                pal.Add((int)(r / c.Count) << 16 | (int)(g / c.Count) << 8 | (int)(b / c.Count));
            }
            return pal.ToArray();
        }

        static void Lzw(byte[] datos, BinaryWriter bw)
        {
            const int CLEAR = 256, EOI = 257;
            Dictionary<int, int> dic = new Dictionary<int, int>();
            int sig = 258, tam = 9;
            List<byte> salida = new List<byte>();
            int acum = 0, nbits = 0;
            Action<int> emitir = code =>
            {
                acum |= code << nbits; nbits += tam;
                while (nbits >= 8) { salida.Add((byte)(acum & 255)); acum >>= 8; nbits -= 8; }
            };
            emitir(CLEAR);
            int prefijo = datos[0];
            for (int i = 1; i < datos.Length; i++)
            {
                int k = datos[i];
                int clave = (prefijo << 8) | k;
                int code;
                if (dic.TryGetValue(clave, out code)) { prefijo = code; continue; }
                emitir(prefijo);
                int asignado = sig++;
                dic[clave] = asignado;
                if (asignado >= (1 << tam) && tam < 12) tam++;
                if (asignado == 4095) { emitir(CLEAR); dic.Clear(); sig = 258; tam = 9; }
                prefijo = k;
            }
            emitir(prefijo);
            emitir(EOI);
            if (nbits > 0) salida.Add((byte)(acum & 255));
            for (int i = 0; i < salida.Count; i += 255)
            {
                int n = Math.Min(255, salida.Count - i);
                bw.Write((byte)n);
                bw.Write(salida.GetRange(i, n).ToArray());
            }
        }
    }
}
