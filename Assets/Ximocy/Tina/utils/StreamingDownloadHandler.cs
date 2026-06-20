using System.Text;
using UnityEngine.Networking;

namespace Ximocy.Tina
{
    /// <summary>
    /// UnityWebRequest 使用的流式下载处理程序。
    /// 将收到的字节累积到缓冲区，并通过 GetNewData() 返回自上次读取后新增的文本。
    /// </summary>
    internal class StreamingDownloadHandler : DownloadHandlerScript
    {
        private readonly StringBuilder _buffer = new StringBuilder();
        private readonly object _lock = new object();

        public StreamingDownloadHandler() : base(new byte[4096]) { }

        protected override bool ReceiveData(byte[] data, int dataLength)
        {
            if (data == null || dataLength <= 0) return true;
            lock (_lock)
            {
                _buffer.Append(Encoding.UTF8.GetString(data, 0, dataLength));
            }
            return true;
        }

        /// <summary>
        /// 获取新增文本并清空内部缓冲区。
        /// </summary>
        public string GetNewData()
        {
            lock (_lock)
            {
                if (_buffer.Length == 0) return null;
                var data = _buffer.ToString();
                _buffer.Clear();
                return data;
            }
        }

        protected override string GetText()
        {
            lock (_lock) { return _buffer.ToString(); }
        }
    }
}