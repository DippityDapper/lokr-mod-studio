using System;

namespace Lokr.Studio.Art.Krita
{
	/// <summary>Decompresses the LZF data Krita writes in its tile files (the liblzf format).</summary>
	public static class KraLzf
	{
		/// <summary>Decompresses input[offset, offset + length) into output from outOffset, returning the bytes written, or -1 when the data is malformed or too long.</summary>
		public static int Decompress(byte[] input, int offset, int length, byte[] output, int outOffset, int outLength)
		{
			int ip = offset;
			int end = offset + length;
			int op = outOffset;
			int opEnd = outOffset + outLength;
			while (ip < end)
			{
				int ctrl = input[ip++];
				if (ctrl < 32)
				{
					int n = ctrl + 1;
					if (op + n > opEnd || ip + n > end)
						return -1;
					Buffer.BlockCopy(input, ip, output, op, n);
					ip += n;
					op += n;
					continue;
				}
				int len = ctrl >> 5;
				int from = op - ((ctrl & 31) << 8) - 1;
				if (len == 7)
				{
					if (ip >= end)
						return -1;
					len += input[ip++];
				}
				if (ip >= end)
					return -1;
				from -= input[ip++];
				len += 2;
				if (op + len > opEnd || from < outOffset)
					return -1;
				if (from + len <= op)
				{
					Buffer.BlockCopy(output, from, output, op, len);
					op += len;
				}
				else
				{
					for (int i = 0; i < len; i++)
						output[op++] = output[from++];
				}
			}
			return op - outOffset;
		}
	}
}
