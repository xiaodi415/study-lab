using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Buffers.Binary;

namespace Collector.Devices
{
    /// <summary>
    /// 自定义串口协议帧格式
    /// AA 55 | LEN(1) | PAYLOAD(4) | CHECKSUM(1)
    /// CHECKSUM = (LEN + PAYLOAD 各字节累加) & 0xFF
    /// </summary>
    public static class SerialFrameCodec
    {
        public const byte Header1 = 0xAA;
        public const byte Header2 = 0x55;
        public const int PayloadLength = 4;

        /// <summary>把 float 编成一帧</summary>
        public static byte[] Encode(float value)
        {
            var frame = new byte[2 + 1 + PayloadLength + 1];   // 8 字节
            frame[0] = Header1;
            frame[1] = Header2;
            frame[2] = PayloadLength;                          // 长度 = 4

            // 小端写入 4 字节 float，跨平台一致
            BinaryPrimitives.WriteSingleLittleEndian(frame.AsSpan(3), value);

            frame[^1] = Checksum(frame.AsSpan(2, 1 + PayloadLength));   // 校验长度+数据
            return frame;
        }

        /// <summary>解析一帧；返回是否成功，并给出数据与帧长度</summary>
        public static bool TryDecode(byte[] data, out float value, out int frameLength)
        {
            value = 0;
            frameLength = 0;

            if (data.Length < 3) return false;
            if (data[0] != Header1 || data[1] != Header2) return false;

            int len = data[2];
            if (len != PayloadLength) return false;

            int total = 2 + 1 + len + 1;
            if (data.Length < total) return false;

            byte expected = Checksum(data.AsSpan(2, 1 + len));
            if (data[3 + len] != expected) return false;

            value = BinaryPrimitives.ReadSingleLittleEndian(data.AsSpan(3, len));
            frameLength = total;
            return true;
        }

        private static byte Checksum(ReadOnlySpan<byte> data)
        {
            int sum = 0;
            for (int i = 0; i < data.Length; i++) sum += data[i];
            return (byte)(sum & 0xFF);
        }
    }
}
