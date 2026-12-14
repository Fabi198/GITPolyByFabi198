using PdfSharp.Drawing;
using PdfSharp.Pdf;
using PdfSharp.Pdf.Content;
using PdfSharp.Pdf.Content.Objects;
using PdfSharp.Pdf.IO;
using System.IO;
using System.Text;

namespace GITPolyByFabi198.Services.LabelServices
{
    internal static class PdfLabelProcessor
    {
        public static string AdecuarEtiquetaParaHojaA4(string rutaPdfOriginal)
        {
            string rutaPdfA4 = Path.Combine(
                Path.GetDirectoryName(rutaPdfOriginal) ?? Path.GetTempPath(),
                Path.GetFileNameWithoutExtension(rutaPdfOriginal) + "_a4.pdf");

            using (var form = XPdfForm.FromFile(rutaPdfOriginal))
            using (var docA4 = new PdfDocument())
            {
                PdfPage pageA4 = docA4.AddPage();
                pageA4.Size = PdfSharp.PageSize.A4;

                using (XGraphics gfx = XGraphics.FromPdfPage(pageA4))
                {
                    double anchoDestino = XUnit.FromCentimeter(10.0).Point;
                    double altoDestino = XUnit.FromCentimeter(15.0).Point;
                    double margen = XUnit.FromCentimeter(1.0).Point;

                    gfx.DrawImage(form, new XRect(margen, margen, anchoDestino, altoDestino));
                }

                docA4.Save(rutaPdfA4);
            }

            return rutaPdfA4;
        }

        public static string RecortarEtiquetaTermica(string rutaPdfOriginal)
        {
            string rutaPdfRecortado = rutaPdfOriginal.Replace(".pdf", "_recortado.pdf");

            using (PdfDocument pdfDocument = PdfReader.Open(rutaPdfOriginal, PdfDocumentOpenMode.Modify))
            {
                PdfPage pagina = pdfDocument.Pages[0];
                var rect = new XRect(10, 0, 300, 600);
                var cropRect = new PdfRectangle(rect);

                pagina.CropBox = cropRect;
                pagina.MediaBox = cropRect;

                pdfDocument.Save(rutaPdfRecortado);
            }

            return rutaPdfRecortado;
        }

        public static string ExtraerTextoDeBytesPdf(byte[] pdfBytes)
        {
            using var ms = new MemoryStream(pdfBytes);
            using var doc = PdfReader.Open(ms, PdfDocumentOpenMode.ReadOnly);
            return ExtraerTextoDePagina(doc.Pages[0]);
        }

        private static string ExtraerTextoDePagina(PdfPage page)
        {
            var sb = new StringBuilder();
            var content = ContentReader.ReadContent(page);

            void ExtraerObjetos(CObject obj)
            {
                if (obj is COperator op)
                {
                    if (op.OpCode.Name == OpCodeName.Tj.ToString() ||
                        op.OpCode.Name == OpCodeName.TJ.ToString())
                    {
                        foreach (var operand in op.Operands)
                        {
                            if (operand is CString cStr)
                                sb.Append(cStr.Value);
                            else if (operand is CArray cArr)
                            {
                                foreach (var item in cArr)
                                    if (item is CString subStr)
                                        sb.Append(subStr.Value);
                            }
                        }
                        sb.Append(' ');
                    }
                }
                else if (obj is CSequence seq)
                {
                    foreach (var item in seq)
                        ExtraerObjetos(item);
                }
            }

            ExtraerObjetos(content);
            return sb.ToString();
        }
    }
}