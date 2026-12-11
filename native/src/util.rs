use std::path::Path;

#[derive(Clone, Copy, PartialEq, Eq)]
pub enum FileKind {
    Markdown,
    Code,
    Json,
    Csv,
    Image,
    Archive,
    Pdf,
    Office,
    Unsupported,
}

pub fn ext_of(path: &Path) -> String {
    path.extension()
        .and_then(|e| e.to_str())
        .unwrap_or("")
        .to_ascii_lowercase()
}

pub fn kind_of(ext: &str) -> FileKind {
    match ext {
        "md" | "markdown" | "mdx" | "mdown" => FileKind::Markdown,
        "json" | "jsonc" => FileKind::Json,
        "csv" | "tsv" => FileKind::Csv,
        "png" | "jpg" | "jpeg" | "gif" | "webp" | "bmp" | "ico" | "avif" => FileKind::Image,
        "zip" | "tar" | "gz" | "tgz" | "7z" | "rar" | "bz2" | "xz" => FileKind::Archive,
        "pdf" => FileKind::Pdf,
        "doc" | "docx" | "xls" | "xlsx" | "xlsm" | "ppt" | "pptx" | "odt" | "ods" | "odp" => {
            FileKind::Office
        }
        "exe" | "dll" | "so" | "dylib" | "bin" | "dat" | "db" | "sqlite" | "sqlite3" | "psd"
        | "ai" | "heic" | "iso" | "dmg" | "class" | "pyc" | "woff" | "woff2" | "ttf" | "otf" => {
            FileKind::Unsupported
        }
        _ => FileKind::Code,
    }
}

/// Decode a text file, preserving the usual Windows encodings. Returns the text
/// plus a short encoding label for the status bar.
pub fn read_text(path: &Path) -> Result<(String, &'static str), String> {
    let bytes = std::fs::read(path).map_err(|e| format!("读取失败：{e}"))?;
    if let Some((text, enc)) = decode(bytes) {
        Ok((text, enc))
    } else {
        Err("二进制文件".to_owned())
    }
}

fn decode(mut bytes: Vec<u8>) -> Option<(String, &'static str)> {
    if bytes.starts_with(&[0xEF, 0xBB, 0xBF]) {
        bytes.drain(0..3);
        return String::from_utf8(bytes).ok().map(|s| (s, "utf-8 bom"));
    }
    if bytes.starts_with(&[0xFF, 0xFE]) {
        bytes.drain(0..2);
        let units: Vec<u16> = bytes
            .chunks_exact(2)
            .map(|c| u16::from_le_bytes([c[0], c[1]]))
            .collect();
        return String::from_utf16(&units).ok().map(|s| (s, "utf-16 le"));
    }
    if bytes.starts_with(&[0xFE, 0xFF]) {
        bytes.drain(0..2);
        let units: Vec<u16> = bytes
            .chunks_exact(2)
            .map(|c| u16::from_be_bytes([c[0], c[1]]))
            .collect();
        return String::from_utf16(&units).ok().map(|s| (s, "utf-16 be"));
    }
    if bytes.iter().take(8192).any(|b| *b == 0) {
        return None;
    }
    if let Ok(s) = std::str::from_utf8(&bytes) {
        return Some((s.to_owned(), "utf-8"));
    }
    let (cow, _, had_errors) = encoding_rs::GB18030.decode(&bytes);
    if had_errors {
        let (cow, _, _) = encoding_rs::WINDOWS_1252.decode(&bytes);
        Some((cow.into_owned(), "windows-1252"))
    } else {
        Some((cow.into_owned(), "gb18030"))
    }
}

pub fn human_size(n: u64) -> String {
    const UNITS: [&str; 5] = ["B", "KB", "MB", "GB", "TB"];
    let mut value = n as f64;
    let mut unit = 0;
    while value >= 1024.0 && unit < UNITS.len() - 1 {
        value /= 1024.0;
        unit += 1;
    }
    if unit == 0 {
        format!("{n} B")
    } else if value >= 100.0 {
        format!("{value:.0} {}", UNITS[unit])
    } else {
        format!("{value:.1} {}", UNITS[unit])
    }
}

pub fn shorten_middle(s: &str, max: usize) -> String {
    let chars: Vec<char> = s.chars().collect();
    if chars.len() <= max || max < 8 {
        return s.to_owned();
    }
    let head: String = chars[..max / 2 - 2].iter().collect();
    let tail: String = chars[chars.len() - max / 2 + 1..].iter().collect();
    format!("{head}…{tail}")
}

pub fn open_external(path: &std::path::Path) {
    let target = path.to_string_lossy().to_string();
    #[cfg(windows)]
    {
        let _ = std::process::Command::new("cmd")
            .args(["/C", "start", "", &target])
            .spawn();
    }
    #[cfg(not(windows))]
    {
        let _ = std::process::Command::new("xdg-open").arg(&target).spawn();
    }
}

pub fn print_file(path: &std::path::Path) {
    #[cfg(windows)]
    {
        use std::os::windows::ffi::OsStrExt;
        use windows_sys::Win32::UI::Shell::ShellExecuteW;
        let wide = |text: &std::ffi::OsStr| -> Vec<u16> {
            text.encode_wide().chain(std::iter::once(0)).collect()
        };
        let operation = wide(std::ffi::OsStr::new("print"));
        let file = wide(path.as_os_str());
        let result = unsafe {
            ShellExecuteW(
                std::ptr::null_mut(),
                operation.as_ptr(),
                file.as_ptr(),
                std::ptr::null(),
                std::ptr::null(),
                1,
            )
        };
        if result as isize <= 32 {
            open_external(path);
        }
    }
    #[cfg(not(windows))]
    {
        open_external(path);
    }
}

pub fn reveal(path: &std::path::Path) {
    #[cfg(windows)]
    {
        let _ = std::process::Command::new("explorer")
            .arg(format!("/select,{}", path.display()))
            .spawn();
    }
}
