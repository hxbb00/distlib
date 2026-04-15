using System;
using System.CodeDom;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace LauncherReplacer
{
    public partial class Form1 : Form
    {
        private static byte[] EndCdrSignature = { 0x00, 0x4B, 0x05, 0x06 };
        private readonly string EmbedExeName = nameof(LauncherReplacer) + ".t64.exe";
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

                string exeTmplPath = targetExePath + ".tmpl";
                if (!File.Exists(exeTmplPath))
                {
                    MessageBox.Show(this, $"{exeTmplPath}\n不存在, 不符合要求，无法替换！", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                string dirPath = Path.GetDirectoryName(targetExePath);
                string python3Path = Path.Combine(Path.GetDirectoryName(dirPath), "python3.exe");
                if (!File.Exists(python3Path))
                {
                    MessageBox.Show(this, $"{python3Path}\n不存在, 不符合要求，无法替换！", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                // 5. 读取目标文件
                byte[] targetBytes = File.ReadAllBytes(targetExePath);

                // ==============================
                // 🔍 验证是否包含签名
                // ==============================
                if (!ContainsSignature(targetBytes, EndCdrSignature))
                {
                    MessageBox.Show("文件验证失败：未找到有效签名！", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                // 4. 读取内嵌资源 a.exe
                byte[] resourceBytes = GetEmbeddedResource(EmbedExeName);

                // 6. 计算 Hash 对比
                string hashResource = GetMd5Hash(resourceBytes);
                string hashTarget = GetMd5Hash(targetBytes);

                if (hashResource == hashTarget)
                {
                    MessageBox.Show(this, "文件已替换过，无需重复操作！", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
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

                File.Copy(targetExePath, backupPath, true);

                // 7. 执行替换
                File.WriteAllBytes(targetExePath, resourceBytes);

                MessageBox.Show(this, $"替换成功！原文件已备份至：\n{backupPath}", "完成", MessageBoxButtons.OK, MessageBoxIcon.None);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"替换失败！错误：\n{ex.Message}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        /// <summary>
        /// 检查字节数组中是否包含指定的签名
        /// </summary>
        private bool ContainsSignature(byte[] data, byte[] signature)
        {
            if (data == null || signature == null || signature.Length == 0 || data.Length < signature.Length)
                return false;

            // 遍历所有可能的起始位置
            for (int i = 0; i <= data.Length - signature.Length; i++)
            {
                bool match = true;
                // 逐字节对比
                for (int j = 0; j < signature.Length; j++)
                {
                    if (data[i + j] != signature[j])
                    {
                        match = false;
                        break;
                    }
                }
                if (match)
                    return true;
            }
            return false;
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
