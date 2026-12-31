# YesMarkdown 公式与流程图综合测试

> 打开本文件后点击工具栏的 **YesMarkdown** 图标即可实时预览；鼠标悬停在任意流程图、图片或代码块右上角，可点击 **Copy Image / Copy** 一键复制（可直接 `Ctrl+V` 粘贴到知乎、飞书、微信、Word）。

---

## 一、数学公式测试（离线 KaTeX）

### 1. 行内公式

- 质能方程：$E = mc^2$
- 欧拉恒等式：$e^{i\pi} + 1 = 0$
- 二次方程求根公式：$x = \frac{-b \pm \sqrt{b^2 - 4ac}}{2a}$
- 使用 `\( ... \)` 语法：\(\alpha^2 + \beta^2 = \gamma^2\)，以及概率条件公式 \(P(A|B) = \frac{P(B|A)P(A)}{P(B)}\)

### 2. 块级公式（`$$ ... $$`）

高斯积分：

$$
\int_{-\infty}^{+\infty} e^{-x^2}\,dx = \sqrt{\pi}
$$

傅里叶变换：

$$
\hat{f}(\xi) = \int_{-\infty}^{\infty} f(x)\, e^{-2\pi i x \xi}\,dx
$$

级数与极限：

$$
\lim_{n \to \infty} \left(1 + \frac{1}{n}\right)^n = e = \sum_{k=0}^{\infty} \frac{1}{k!}
$$

### 3. 矩阵、行列式与方程组

$$
A = \begin{pmatrix}
a_{11} & a_{12} & \cdots & a_{1n} \\
a_{21} & a_{22} & \cdots & a_{2n} \\
\vdots & \vdots & \ddots & \vdots \\
a_{m1} & a_{m2} & \cdots & a_{mn}
\end{pmatrix}
$$

$$
\begin{cases}
2x + 3y - z = 7 \\
x - y + 4z = 10 \\
3x + 2y + 2z = 15
\end{cases}
$$

### 4. 代码块形式公式（`math` / `latex`）

```math
\nabla \times \mathbf{E} = -\frac{\partial \mathbf{B}}{\partial t}, \qquad
\nabla \times \mathbf{B} = \mu_0 \mathbf{J} + \mu_0 \varepsilon_0 \frac{\partial \mathbf{E}}{\partial t}
```

```latex
\text{Softmax}(z_i) = \frac{e^{z_i}}{\sum_{j=1}^{K} e^{z_j}}
```

---

## 二、流程图与图表测试（离线 Mermaid）

### 1. 流程图（Flowchart - 纵向）

```mermaid
flowchart TD
    C["客户端 / 本地透明加密代理"] -->|"1. 拉取硬件远程证明报告"| E["硬件安全飞地 Enclave (TDX/SEV + NVIDIA CC)"]
    E -->|"2. 返回加密密钥与证明签名"| C
```

```mermaid
flowchart TD
    A([开始编写 Markdown]) --> B[在 Notepad++ 打开文件]
    B --> C{是否是 .md 后缀?}
    C -->|是| D[直接预览]
    C -->|否 / 未保存临时文件| D
    D --> E[离线渲染 KaTeX 公式 & Mermaid 流程图]
    E --> F{需要分享或发布?}
    F -->|发布知乎/微信| G[点击 Copy Image / Ctrl+C]
    F -->|存档发人| H[导出自包含 HTML / PDF]
    G --> I([完成])
    H --> I
```

### 2. 流程图（Flowchart - 横向架构）

```mermaid
flowchart LR
    subgraph 编辑端
        S[Scintilla 编辑器]
    end
    subgraph 渲染管线
        M[Markdig 解析] --> H[HTML 净化与路径重写]
        H --> W[WebView2 离线渲染]
    end
    subgraph 扩展能力
        K[KaTeX 数学公式]
        D[Mermaid 图表]
        C[剪贴板位图/富文本]
    end
    S --> M
    W --> K
    W --> D
    W --> C
```

### 3. 时序图（Sequence Diagram）

```mermaid
sequenceDiagram
    actor User as 用户
    participant Npp as Notepad++
    participant Plugin as YesMarkdown
    participant Web as 知乎编辑页

    User->>Npp: 选中文字或点击 Copy Image
    Npp->>Plugin: 触发复制逻辑
    Plugin-->>User: 写入 UTF-8 富文本 / 纯净 PNG 位图
    User->>Web: 按下 Ctrl+V
    Web-->>User: 文字无乱码 / 图片自动上传成功
```

### 4. 状态图（State Diagram）

```mermaid
stateDiagram-v2
    [*] --> 草稿
    草稿 --> 预览中 : 打开 YesMarkdown
    预览中 --> 实时刷新 : 修改内容
    实时刷新 --> 预览中 : 渲染完成
    预览中 --> 已导出 : 导出 HTML / PDF
    已导出 --> [*]
```

### 5. 甘特图（Gantt Chart）

```mermaid
gantt
    title YesMarkdown 迭代计划
    dateFormat  YYYY-MM-DD
    section 核心改造
    放开后缀与未保存文件支持 :done, a1, 2026-12-20, 1d
    离线 KaTeX 与 Mermaid    :done, a2, after a1, 2d
    修复本地图片与剪贴板复制 :done, a3, after a2, 1d
    section 发布准备
    实机验证与细节微调       :active, b1, after a3, 2d
    提交 Notepad++ 官方列表  :b2, after b1, 2d
```

---

## 三、顺手测试：本地图片与代码块复制

本地相对路径图片（`sample.png`），悬停图片右上角可点 **Copy Image**：

![本地帮助图测试](sample.png)

代码块（悬停右上角可点 **Copy**）：

```csharp
public static double Gaussian(double x, double mu = 0.0, double sigma = 1.0)
{
    double coeff = 1.0 / (sigma * Math.Sqrt(2.0 * Math.PI));
    double exponent = -Math.Pow(x - mu, 2) / (2.0 * sigma * sigma);
    return coeff * Math.Exp(exponent);
}
```
