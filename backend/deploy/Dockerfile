FROM python:3.12-slim
WORKDIR /app
COPY pyproject.toml ./
COPY visionapp ./visionapp
RUN pip install --no-cache-dir ".[postgres]"
COPY recipes ./recipes
COPY prompts ./prompts
ENV VISIONAPP_DATA_DIR=/data
VOLUME ["/data"]
EXPOSE 8000
CMD ["python", "-m", "visionapp", "api", "--host", "0.0.0.0", "--port", "8000"]
