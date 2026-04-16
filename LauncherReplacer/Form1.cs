using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Windows.Forms;

namespace LauncherReplacer
{
    public partial class Form1 : Form
    {
        private static readonly byte[] SheBangSignature = new byte[] { 0x23, 0x21 };
        private static readonly byte[] SheBangZipAppSignature = new byte[] { 0x70, 0x79, 0x74, 0x68, 0x6F, 0x6E, 0x33, 0x2E, 0x65, 0x78, 0x65, 0x0A, 0x50, 0x4B, 0x03, 0x04 };
        private static readonly byte[] EndCdrSignature = { 0x00, 0x4B, 0x05, 0x06 };
        private static readonly string DistlibEmbedExeName = nameof(LauncherReplacer) + ".t64.exe";
        private static readonly string SetuptoolsEmbedExeName = nameof(LauncherReplacer) + ".st64.exe";

        public Form1()
        {
            InitializeComponent();
        }

        private void button_PickExe_Click(object sender, EventArgs e)
        {
            // 创建文件选择对话框
            using (OpenFileDialog openFileDialog = new OpenFileDialog())
            {
                // 设置只选择 exe 文件
                openFileDialog.Filter = "可执行文件 (*.exe)|*.exe|所有文件 (*.*)|*.*";
                openFileDialog.Title = "请选择 EXE 文件";

                // 如果用户点击确定，并且选择了文件
                if (openFileDialog.ShowDialog(this) == DialogResult.OK)
                {
                    // 把选中的文件路径填入文本框
                    textBoxExePath.Text = openFileDialog.FileName;
                }
            }
        }

        private void buttonReplace_Click(object sender, EventArgs e)
        {
            // 1. 获取目标路径
            string targetExePath = textBoxExePath.Text.Trim();

            // 2. 空值检查
            if (string.IsNullOrEmpty(targetExePath))
            {
                MessageBox.Show(this, "请先选择 EXE 文件！", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            // 3. 文件存在检查
            if (!File.Exists(targetExePath))
            {
                MessageBox.Show(this, "目标文件不存在！", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            try
            {
                // ==============================================
                // 🔴 关键：禁止替换自己本身
                // ==============================================
                string currentExePath = Assembly.GetExecutingAssembly().Location;
                if (string.Equals(targetExePath.Replace("\\", "/"), currentExePath.Replace("\\", "/"), StringComparison.OrdinalIgnoreCase))
                {
                    MessageBox.Show(this, "禁止替换程序自身！", "安全阻止", MessageBoxButtons.OK, MessageBoxIcon.Stop);
                    return;
                }

                // ==============================================
                // 📁 替换前：自动备份原文件（命名：原文件名==）
                // ==============================================
                string backupPath = targetExePath + "==";
                if (File.Exists(backupPath))
                {
                    MessageBox.Show(this, "文件已替换过，无需重复操作！", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                string dirPath = Path.GetDirectoryName(targetExePath);
                string python3Path = Path.Combine(Path.GetDirectoryName(dirPath), "python3.exe");
                if (!File.Exists(python3Path))
                {
                    MessageBox.Show(this, $"{python3Path}\n不存在, 不符合要求，无法替换！", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                byte[] targetTmplBytes = File.ReadAllBytes(targetExePath);

                // ==============================
                // 🔍 验证是否包含签名
                // ==============================
                int endCdr_index = ContainsSignature(targetTmplBytes, EndCdrSignature);
                if (endCdr_index >= 0)
                {
                    int shebang_index = ContainsSignature(targetTmplBytes, SheBangZipAppSignature);
                    if (shebang_index >= 0)
                    {
                        replaceDistlib(targetExePath, backupPath, targetTmplBytes, shebang_index);
                        return;
                    }
                }

                // 5. 读取目标文件
                string exeScriptPath = targetExePath.Substring(0, targetExePath.Length - ".exe".Length) + "-script.py";
                if (!File.Exists(exeScriptPath))
                {
                    MessageBox.Show(this, $"{exeScriptPath}\n不存在, 不符合要求，无法替换！", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                replaceSetuptools(targetExePath, targetTmplBytes, backupPath);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"替换失败！错误：\n{ex.Message}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void replaceSetuptools(string targetExePath, byte[] targetTmplBytes, string backupPath)
        {
            string hashTarget = GetMd5Hash(targetTmplBytes);
            byte[] resourceBytes = GetEmbeddedResource(SetuptoolsEmbedExeName);
            string hashResource = GetMd5Hash(resourceBytes);
            if (hashResource == hashTarget)
            {
                MessageBox.Show(this, "文件已替换过，无需重复操作！", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            File.Move(targetExePath, backupPath);

            // 7. 执行替换
            File.WriteAllBytes(targetExePath, resourceBytes);

            MessageBox.Show(this, $"替换成功！原文件已备份至：\n{backupPath}", "完成", MessageBoxButtons.OK, MessageBoxIcon.None);
        }

        private void replaceDistlib(string targetExePath, string backupPath, byte[] targetTmplBytes, int shebang_index)
        {
            string hashTarget = GetMd5Hash(targetTmplBytes);
            // 4. 读取内嵌资源 a.exe
            byte[] resourceBytes = GetEmbeddedResource(DistlibEmbedExeName);

            int length = targetTmplBytes.Length - shebang_index;
            byte[] finalTargetExe = new byte[resourceBytes.Length + 2 + length];
            Array.Copy(resourceBytes, 0, finalTargetExe, 0, resourceBytes.Length);
            Array.Copy(SheBangSignature, 0, finalTargetExe, resourceBytes.Length, 2);
            Array.Copy(targetTmplBytes, shebang_index, finalTargetExe, resourceBytes.Length + 2, length);

            // 6. 计算 Hash 对比
            string hashResource = GetMd5Hash(finalTargetExe);

            if (hashResource == hashTarget)
            {
                MessageBox.Show(this, "文件已替换过，无需重复操作！", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            File.Move(targetExePath, backupPath);

            // 7. 执行替换
            File.WriteAllBytes(targetExePath, finalTargetExe);

            MessageBox.Show(this, $"替换成功！原文件已备份至：\n{backupPath}", "完成", MessageBoxButtons.OK, MessageBoxIcon.None);
        }

        /// <summary>
        /// 检查字节数组中是否包含指定的签名
        /// </summary>
        private int ContainsSignature(byte[] data, byte[] signature)
        {
            if (data == null || signature == null || signature.Length == 0 || data.Length < signature.Length)
                return -1;

            // 遍历所有可能的起始位置
            for (int i = 0; i <= data.Length - signature.Length; i++)
            {
                int match = i;
                // 逐字节对比
                for (int j = 0; j < signature.Length; j++)
                {
                    if (data[i + j] != signature[j])
                    {
                        match = -1;
                        break;
                    }
                }
                if (match >= 0)
                    return match;
            }
            return -1;
        }


        // 读取内嵌资源
        private byte[] GetEmbeddedResource(string resourceName)
        {
            // 自动匹配资源名（支持 命名空间.a.exe）
            var assembly = Assembly.GetExecutingAssembly();
            var allResources = assembly.GetManifestResourceNames();

            foreach (var res in allResources)
            {
                if (res.EndsWith(resourceName, StringComparison.OrdinalIgnoreCase))
                {
                    using (Stream stream = assembly.GetManifestResourceStream(res))
                    using (MemoryStream ms = new MemoryStream())
                    {
                        stream.CopyTo(ms);
                        return ms.ToArray();
                    }
                }
            }

            throw new Exception("未找到内嵌资源：" + resourceName);
        }

        // 计算 MD5 Hash
        private string GetMd5Hash(byte[] data)
        {
            using (MD5 md5 = MD5.Create())
            {
                byte[] hashBytes = md5.ComputeHash(data);
                return BitConverter.ToString(hashBytes).Replace("-", "").ToLower();
            }
        }
    }
}
