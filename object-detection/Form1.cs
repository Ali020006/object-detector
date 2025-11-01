using Emgu.CV;
using Emgu.CV.Dnn;
using Emgu.CV.Structure;
using Emgu.CV.Util;
namespace object_detection
{
    public partial class Form1 : Form
    {
        private VideoCapture _capture;
        private Net _net;
        private string[] _labels;
        private int _inpWidth = 416;
        private int _inpHeight = 416;
        private float _confThreshold = 0.5f;
        private float _nmsThreshold = 0.4f;
        private string[] _outputLayerNames;
        private bool _running = false;
        public Form1()
        {
            InitializeComponent();
            LoadModel();
        }
        private void LoadModel()
        {
            try
            {
                string yoloPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "models");
                string cfg = Path.Combine(yoloPath, "yolov4.cfg");
                string weights = Path.Combine(yoloPath, "yolov4.weights");
                string names = Path.Combine(yoloPath, "coco.names");

                if (!File.Exists(cfg) || !File.Exists(weights) || !File.Exists(names))
                {
                    MessageBox.Show("Model dosyalarýný models klasörüne koy ve Copy if newer yap. (cfg, weights, names)");
                    return;
                }

                _labels = File.ReadAllLines(names);

                _net = DnnInvoke.ReadNetFromDarknet(cfg, weights);
                _net.SetPreferableBackend(Emgu.CV.Dnn.Backend.Default);
                _net.SetPreferableTarget(Emgu.CV.Dnn.Target.Cpu);

                _outputLayerNames = _net.UnconnectedOutLayersNames;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Model yüklenirken hata: " + ex.Message);
            }
        }
        private void StartCamera()
        {
            if (_capture != null)
                return;

            try
            {
                _capture = new VideoCapture(0);
                _capture.ImageGrabbed += Capture_ImageGrabbed;
                _capture.Start();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Kamera baþlatýlýrken hata: " + ex.Message);
            }
        }
        private void StopCamera()
        {
            if (_capture != null)
            {
                _capture.Stop();
                _capture.Dispose();
                _capture = null;
            }
        }

        private void Form1_Load(object sender, EventArgs e)
        {
            try
            {
                string basePath = Application.StartupPath;
                string yoloPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "yolo");
                string cfgPath = Path.Combine(yoloPath, "yolov4.cfg");
                string weightsPath = Path.Combine(yoloPath, "yolov4.weights");
                string namesPath = Path.Combine(yoloPath, "coco.names");

                if (!File.Exists(cfgPath) || !File.Exists(weightsPath) || !File.Exists(namesPath))
                {
                    MessageBox.Show("Model dosyalarýný models klasörüne koy ve Copy if newer yap. (cfg, weights, names)");
                    return;
                }

                _labels = File.ReadAllLines(namesPath);

                _net = DnnInvoke.ReadNetFromDarknet(cfgPath, weightsPath);
                _net.SetPreferableBackend(Emgu.CV.Dnn.Backend.Default);
                _net.SetPreferableTarget(Target.Cpu);

                _outputLayerNames = _net.UnconnectedOutLayersNames;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Model yüklenirken hata: " + ex.Message);
            }
        }

        private void buttonStart_Click(object sender, EventArgs e)
        {
            if (_running) return;
            try
            {
                _capture = new VideoCapture(0);
                _capture.ImageGrabbed += Capture_ImageGrabbed;
                _capture.Start();
                _running = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Kamera açýlamadý: " + ex.Message);
            }

        }

        private void buttonStop_Click(object sender, EventArgs e)
        {
            StopCapture();
        }
        private void StopCapture()
        {
            if (_capture != null)
            {
                _capture.ImageGrabbed -= Capture_ImageGrabbed;
                _capture.Stop();
                _capture.Dispose();
                _capture = null;
            }
            _running = false;
        }
        private void Capture_ImageGrabbed(object sender, EventArgs e)
        {
            try
            {
                using (Mat frame = new Mat())
                {
                    _capture.Retrieve(frame);
                    if (frame.IsEmpty) return;

                    using (Mat blob = DnnInvoke.BlobFromImage(frame, 1.0 / 255.0, new Size(_inpWidth, _inpHeight), new MCvScalar(0, 0, 0), true, false))
                    {
                        _net.SetInput(blob);
                        using (VectorOfMat outputs = new VectorOfMat())
                        {
                            _net.Forward(outputs, _outputLayerNames);

                            List<Rectangle> boxes = new List<Rectangle>();
                            List<float> confidences = new List<float>();
                            List<int> classIds = new List<int>();

                            for (int k = 0; k < outputs.Size; k++)
                            {
                                Mat result = outputs[k];
                                float[] data = new float[result.Cols];
                                for (int i = 0; i < result.Rows; i++)
                                {
                                    result.Row(i).CopyTo(data);
                                    float score = data[4];
                                    if (score < _confThreshold) continue;

                                    float maxClassScore = 0;
                                    int classId = -1;
                                    for (int j = 5; j < data.Length; j++)
                                    {
                                        if (data[j] > maxClassScore)
                                        {
                                            maxClassScore = data[j];
                                            classId = j - 5;
                                        }
                                    }
                                    float conf = score * maxClassScore;
                                    if (conf > _confThreshold)
                                    {
                                        int centerX = (int)(data[0] * frame.Width);
                                        int centerY = (int)(data[1] * frame.Height);
                                        int width = (int)(data[2] * frame.Width);
                                        int height = (int)(data[3] * frame.Height);
                                        int left = centerX - width / 2;
                                        int top = centerY - height / 2;
                                        boxes.Add(new Rectangle(left, top, width, height));
                                        confidences.Add(conf);
                                        classIds.Add(classId);
                                    }
                                }
                            }


                            int[] indices = DnnInvoke.NMSBoxes(boxes.ToArray(), confidences.ToArray(), _confThreshold, _nmsThreshold);


                            for (int i = 0; i < indices.Length; i++)
                            {
                                int idx = indices[i];
                                Rectangle box = boxes[idx];
                                CvInvoke.Rectangle(frame, box, new MCvScalar(0, 255, 0), 2);
                                string label = (classIds[idx] >= 0 && classIds[idx] < _labels.Length) ? _labels[classIds[idx]] : "obj";
                                string text = $"{label} {confidences[idx]:0.00}";
                                CvInvoke.PutText(frame, text, new Point(Math.Max(box.X, 0), Math.Max(box.Y - 5, 10)),
                                    Emgu.CV.CvEnum.FontFace.HersheySimplex, 0.5, new MCvScalar(0, 255, 0), 1);
                            }
                        }
                    }


                    var bmp = frame.ToBitmap();

                    if (pictureBox1.InvokeRequired)
                    {
                        pictureBox1.Invoke(new Action(() =>
                        {
                            pictureBox1.Image?.Dispose();
                            pictureBox1.Image = bmp;
                        }));
                    }
                    else
                    {
                        pictureBox1.Image?.Dispose();
                        pictureBox1.Image = bmp;
                    }
                }
            }
            catch (Exception ex)
            {

                Console.WriteLine("Frame iþlenirken hata: " + ex.Message);
            }
        }
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            StopCapture();
            _net?.Dispose();
            base.OnFormClosing(e);
        }
    }
}
